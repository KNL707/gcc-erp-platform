using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.CampaignManagement.Infrastructure.Messaging;

public sealed class WorkflowStepExecutor(
    ITenantStore tenantStore,
    ITenantConnectionResolver connResolver,
    IEmailDispatcher emailDispatcher,
    ISdrNotificationService sdrNotificationService,
    IContactTagService contactTagService,
    ILoggerFactory loggerFactory,
    ILogger<WorkflowStepExecutor> logger)
    : IConsumer<EnrollmentStepAdvanced>
{
    public async Task Consume(ConsumeContext<EnrollmentStepAdvanced> context)
    {
        var evt = context.Message;

        // Resolve the tenant explicitly from the event payload — no
        // dependency on ITenantContext, which only works inside an HTTP
        // request pipeline.
        var tenant = await tenantStore.FindByIdAsync(
            new TenantId(evt.TenantId), context.CancellationToken);

        if (tenant is null)
        {
            logger.LogWarning(
                "WorkflowStepExecutor: tenant {TenantId} not found — skipping enrollment {EnrollmentId}",
                evt.TenantId, evt.EnrollmentId);
            return;
        }

        var connString = connResolver.Resolve(tenant.Slug, "marketing");

        var optionsBuilder = new DbContextOptionsBuilder<MarketingDbContext>();
        optionsBuilder.UseSqlServer(connString);

        var fixedTenantContext = new FixedTenantContext(evt.TenantId);

        // FIXED — Session 3: TenantReadOnlySaveChangesInterceptor was
        // missing here (only PoolTenantConnectionInterceptor had been added
        // in an earlier pass). Same class of gap as CampaignOutboxPublisher/
        // SdrNotificationService/CampaignSendWorker (Session 2) — without it,
        // a suspended/read-only tenant's enrollments would still advance and
        // trigger sends. tenantStore is already a constructor dependency
        // here, so this is a one-line addition.
        optionsBuilder.AddInterceptors(
            new TenantReadOnlySaveChangesInterceptor(fixedTenantContext, tenantStore),
            new PoolTenantConnectionInterceptor(
                fixedTenantContext, loggerFactory.CreateLogger<PoolTenantConnectionInterceptor>()));

        // Fixed resolvers — same pattern as the design-time factory (rule 5.3)
        // and CampaignOutboxPublisher.cs. IsResolved = true so the global
        // query filter evaluates CurrentTenantId from a fixed value instead
        // of throwing.
        await using var db = new MarketingDbContext(
            optionsBuilder.Options,
            new FixedSchemaResolver("marketing"),
            fixedTenantContext);

        // WorkflowStep is an owned entity — only reachable via the parent
        // WorkflowCampaign's Steps collection, loaded with Include().
        var campaign = await db.WorkflowCampaigns
            .Include(w => w.Steps)
            .AsNoTracking()
            .FirstOrDefaultAsync(
                w => w.Id == new WorkflowCampaignId(evt.WorkflowCampaignId)
                  && w.TenantId == new TenantId(evt.TenantId),
                context.CancellationToken);

        var step = campaign?.FindStep(new StepId(evt.StepId));

        if (step is null)
        {
            logger.LogWarning(
                "WorkflowStepExecutor: step {StepId} not found for enrollment {EnrollmentId} — skipping execution",
                evt.StepId, evt.EnrollmentId);
            return;
        }

        logger.LogInformation(
            "WorkflowStepExecutor: executing {ActionType} for enrollment {EnrollmentId}, step {StepLabel}",
            step.ActionType, evt.EnrollmentId, step.Name);

        switch (step.ActionType)
        {
            case StepActionType.SendEmail:
                await ExecuteSendEmailAsync(db, evt, step, context.CancellationToken);
                break;

            case StepActionType.AlertSDR:
                await sdrNotificationService.AlertAsync(
                    evt.ContactId, evt.TenantId, step.ActionData, context.CancellationToken);
                break;

            case StepActionType.TagContact:
                await contactTagService.ApplyTagAsync(
                    evt.ContactId, evt.TenantId, step.ActionData, context.CancellationToken);
                break;

            case StepActionType.Wait:
                logger.LogInformation(
                    "WorkflowStepExecutor: Wait step for enrollment {EnrollmentId} — " +
                    "no scheduler wired yet, transition must be advanced manually",
                    evt.EnrollmentId);
                break;

            default:
                logger.LogWarning(
                    "WorkflowStepExecutor: unrecognized ActionType {ActionType} for step {StepId}",
                    step.ActionType, evt.StepId);
                break;
        }
    }

    // ── Session 3 — the real send trigger ────────────────────────────────────
    //
    // CreateWorkflowCampaign.razor's SendEmail step picker is a real
    // RadzenDropDown bound to EmailTemplateDto.Id (a Guid) — confirmed, not
    // free text — so ActionData here is reliably well-formed. Still parsed
    // defensively (matching Session 2's CampaignSendWorker philosophy): one
    // malformed/missing/archived template fails this one enrollment's step
    // with a clear log line, it does not throw and take down MassTransit's
    // message processing for every other enrollment.
    //
    // evt.ContactEmail comes straight off the event (Session 3 — see
    // CampaignEnrollment.Email / EnrollmentStepAdvanced) — no DB lookup, no
    // cross-context call, exactly the ADR-004-compliant shape Session 2
    // established for Single Send campaigns.
    private async Task ExecuteSendEmailAsync(
        MarketingDbContext db,
        EnrollmentStepAdvanced evt,
        WorkflowStep step,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(evt.ContactEmail))
        {
            logger.LogWarning(
                "WorkflowStepExecutor: enrollment {EnrollmentId} has no ContactEmail on file — " +
                "skipping SendEmail step {StepId}. (Enrollments created before Session 3 will hit " +
                "this until re-enrolled — email was not captured at enroll time before this change.)",
                evt.EnrollmentId, evt.StepId);
            return;
        }

        if (!Guid.TryParse(step.ActionData, out var templateGuid))
        {
            logger.LogWarning(
                "WorkflowStepExecutor: step {StepId}'s ActionData ('{ActionData}') is not a valid " +
                "template reference — skipping SendEmail for enrollment {EnrollmentId}",
                evt.StepId, step.ActionData, evt.EnrollmentId);
            return;
        }

        var template = await db.EmailTemplates
            .FirstOrDefaultAsync(
                t => t.Id == new EmailTemplateId(templateGuid) && t.TenantId == new TenantId(evt.TenantId),
                ct);

        if (template is null)
        {
            logger.LogWarning(
                "WorkflowStepExecutor: template {TemplateId} not found — skipping SendEmail for " +
                "enrollment {EnrollmentId}, step {StepId}",
                templateGuid, evt.EnrollmentId, evt.StepId);
            return;
        }

        if (template.IsArchived)
        {
            logger.LogWarning(
                "WorkflowStepExecutor: template {TemplateId} is archived — skipping SendEmail for " +
                "enrollment {EnrollmentId}, step {StepId}",
                templateGuid, evt.EnrollmentId, evt.StepId);
            return;
        }

        try
        {
            await emailDispatcher.SendDirectAsync(
                evt.ContactEmail!, template.Subject, template.HtmlBody, evt.TenantId, ct);

            logger.LogInformation(
                "WorkflowStepExecutor: sent template {TemplateId} to {ContactEmail} for enrollment {EnrollmentId}",
                templateGuid, evt.ContactEmail, evt.EnrollmentId);
        }
        catch (Exception ex)
        {
            // No CampaignSendAttempt-style tracking row for workflow sends —
            // that's Single Send-specific (Session 2). A failure here is
            // logged and swallowed rather than thrown, matching this
            // consumer's existing behavior for every other step type (none
            // of them throw on failure either) — a bad send must not cause
            // MassTransit to redeliver/retry the whole message indefinitely.
            logger.LogError(ex,
                "WorkflowStepExecutor: failed to send template {TemplateId} to {ContactEmail} for " +
                "enrollment {EnrollmentId}",
                templateGuid, evt.ContactEmail, evt.EnrollmentId);
        }
    }

    // Minimal fixed resolvers — same pattern used by the design-time factory
    // (rule 5.3) and CampaignOutboxPublisher.cs. Avoids any dependency on
    // the per-request ITenantContext.
    private sealed class FixedSchemaResolver(string schema) : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => schema;
    }

    private sealed class FixedTenantContext(Guid tenantId) : ITenantContext
    {
        public TenantId CurrentTenantId => new(tenantId);
        public string CurrentTenantSlug => "__background-worker__";
        public bool IsResolved => true;
    }
}

// ===========================================================================
// REGISTRATION — unchanged. Still registered via:
//   x.AddCampaignManagementConsumers();
// inside AddMassTransit(x => { ... }) in Program.cs.
//
// DI lifetime note: WorkflowStepExecutor is resolved as Scoped by MassTransit
// per message (MassTransit creates a DI scope per Consume() call). It no
// longer depends on the ambient MarketingDbContext registration, so its
// scope lifetime is irrelevant to the tenant-resolution fix — only
// ITenantStore, ITenantConnectionResolver, and the three stub services
// need to resolve, all of which are registered without per-request state.
// ===========================================================================