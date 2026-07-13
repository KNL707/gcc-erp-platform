using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.CampaignManagement.Domain.DomainEvents;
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

        // FIXED — this context was previously built with zero interceptors, meaning
        // workflow-triggered writes (send email, tag contact, alert SDR, advance
        // enrollment) never set SESSION_CONTEXT. Once RLS is live on the marketing
        // schema (Sessions 3-4), every one of these writes would have silently
        // affected zero rows for Standard-tier tenants. FixedTenantContext already
        // has IsResolved => true, so the interceptor fires correctly immediately.
        optionsBuilder.AddInterceptors(new PoolTenantConnectionInterceptor(
            new FixedTenantContext(evt.TenantId),
            loggerFactory.CreateLogger<PoolTenantConnectionInterceptor>()));

        // Fixed resolvers — same pattern as the design-time factory (rule 5.3)
        // and CampaignOutboxPublisher.cs. IsResolved = true so the global
        // query filter evaluates CurrentTenantId from a fixed value instead
        // of throwing.
        await using var db = new MarketingDbContext(
            optionsBuilder.Options,
            new FixedSchemaResolver("marketing"),
            new FixedTenantContext(evt.TenantId));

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
                await emailDispatcher.SendAsync(
                    evt.ContactId, evt.TenantId, step.ActionData, context.CancellationToken);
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