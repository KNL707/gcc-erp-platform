using System.Text.Json;
using IESEnterprise.ActivityLog.Domain.Aggregates;
using IESEnterprise.ActivityLog.Domain.Ports.Repositories;
using IESEnterprise.ActivityLog.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.WhatsAppGateway.Domain;
using IESEnterprise.WhatsAppGateway.Domain.Ports;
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
    // WA-4 Part 2 (Productivity Gap Closure Plan, Track 5) — same DI pattern
    // as emailDispatcher above, resolved once per DI scope (MassTransit
    // creates one scope per Consume() call).
    IWhatsAppProvider whatsAppProvider,
    // WA-3/WA-4 — same DI pattern as whatsAppProvider immediately above.
    // Same design decision as CampaignSendWorker.cs: direct injected call
    // right after a successful send, not a published event.
    IActivityRepository activityRepository,
    Microsoft.Extensions.Configuration.IConfiguration configuration,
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
                await ExecuteSendEmailAsync(db, evt, step, tenant.Slug, context.CancellationToken);
                break;
            // WA-4 Part 2 — new this session.
            case StepActionType.SendWhatsAppMessage:
                await ExecuteSendWhatsAppMessageAsync(evt, step, tenant.Slug, context.CancellationToken);
                break;
            case StepActionType.AlertSDR:
                await ExecuteAlertSdrAsync(evt, step, context.CancellationToken);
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
        string tenantSlug,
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

        // Workflow tracking gap closure — mirrors CampaignSendWorker's Single
        // Send path exactly: create the attempt BEFORE sending (Queued), pass
        // its Id through as Resend's send_attempt_id tag so TrackingSyncWorker
        // (already generic — no changes needed there) can apply delivery/open/
        // click/bounce events to it later, then persist the outcome.
        var attempt = CampaignSendAttempt.Create(
            new TenantId(evt.TenantId), evt.BusinessUnitId, evt.WorkflowCampaignId, evt.ContactId,
            variantLabel: null, stepId: evt.StepId, enrollmentId: evt.EnrollmentId);
        db.CampaignSendAttempts.Add(attempt);
        await db.SaveChangesAsync(ct);

        // P2-11: honour the suppression list on the workflow path too (same rule as CampaignSendWorker).
        // A suppressed recipient is recorded as a failed attempt for audit and is never sent to.
        var suppressionTenantId = new TenantId(evt.TenantId);
        var normalizedEmail = EmailSuppression.Normalize(evt.ContactEmail!);
        var isSuppressed = await db.Set<EmailSuppression>().AsNoTracking()
            .AnyAsync(s => s.TenantId == suppressionTenantId && s.EmailNormalized == normalizedEmail, ct);
        if (isSuppressed)
        {
            attempt.MarkFailed("Suppressed: recipient unsubscribed or blocked.");
            await db.SaveChangesAsync(ct);
            logger.LogInformation(
                "WorkflowStepExecutor: recipient suppressed — not sending template {TemplateId} for enrollment " +
                "{EnrollmentId}, step {StepId}", templateGuid, evt.EnrollmentId, evt.StepId);
            return;
        }

        try
        {
            var useProviderTracking = string.Equals(
                configuration["Email:Provider"], "Resend", StringComparison.OrdinalIgnoreCase);

            var trackingBaseUrl = configuration["Tracking:BaseUrl"];
            if (string.IsNullOrWhiteSpace(trackingBaseUrl))
                trackingBaseUrl = configuration["Tenancy:PublicBaseUrl"];

            // Resend tracks opens itself — injecting our own pixel too would double-count.
            var htmlBody = (useProviderTracking || string.IsNullOrWhiteSpace(trackingBaseUrl))
                ? template.HtmlBody
                : IESEnterprise.CampaignManagement.Infrastructure.Services.EmailTrackingHtml
                    .InjectOpenTrackingPixel(template.HtmlBody!, trackingBaseUrl, tenantSlug, attempt.Id.Value);

            var providerMessageId = await emailDispatcher.SendDirectAsync(
                evt.ContactEmail!, template.Subject, htmlBody, evt.TenantId, ct,
                sendAttemptId: attempt.Id.Value, tenantSlug: tenantSlug);

            attempt.MarkSent(providerMessageId);
            await db.SaveChangesAsync(ct);

            logger.LogInformation(
                "WorkflowStepExecutor: sent template {TemplateId} to {ContactEmail} for enrollment {EnrollmentId} " +
                "(attempt {AttemptId})",
                templateGuid, evt.ContactEmail, evt.EnrollmentId, attempt.Id.Value);
        }
        catch (Exception ex)
        {
            // A failed send still gets recorded (Failed, with ErrorMessage) —
            // logged and swallowed rather than thrown, matching this
            // consumer's existing behavior for every other step type (none
            // of them throw on failure either) — a bad send must not cause
            // MassTransit to redeliver/retry the whole message indefinitely.
            attempt.MarkFailed(ex.Message);
            await db.SaveChangesAsync(ct);

            logger.LogError(ex,
                "WorkflowStepExecutor: failed to send template {TemplateId} to {ContactEmail} for " +
                "enrollment {EnrollmentId} (attempt {AttemptId})",
                templateGuid, evt.ContactEmail, evt.EnrollmentId, attempt.Id.Value);
        }
    }
    // ── AlertSDR — UPDATED this session ──────────────────────────────────────
    //
    // ActionData was previously ALWAYS plain free text (the alert message,
    // nothing else — routed nowhere; also the specific call site that had
    // the confirmed BusinessUnitId=Guid.Empty bug this session fixes). It is
    // now OPTIONALLY a JSON payload {"Message":"...",
    // "TargetRoles":["Role A","Role B"]} when the step was built with the
    // new role-picker UI (CreateWorkflowCampaign.razor).
    //
    // Backward compatibility, deliberately NOT the same as
    // ExecuteSendWhatsAppMessageAsync's malformed-JSON-skips-the-step
    // behavior below: AlertSDR has real pre-existing plain-text steps in
    // production. A JsonException here means "this is old-style plain text,"
    // not "this is corrupt" — so the raw string becomes the message with no
    // target roles, and the step still executes (rather than being skipped).
    private async Task ExecuteAlertSdrAsync(
        EnrollmentStepAdvanced evt,
        WorkflowStep step,
        CancellationToken ct)
    {
        string? message = step.ActionData;
        IReadOnlyList<string>? targetRoles = null;

        if (!string.IsNullOrWhiteSpace(step.ActionData))
        {
            try
            {
                var payload = JsonSerializer.Deserialize<AlertSdrStepPayload>(step.ActionData);
                if (payload is not null)
                {
                    message = payload.Message;
                    targetRoles = payload.TargetRoles;
                }
            }
            catch (JsonException)
            {
                // Old-style plain-text step — not an error, see comment above.
                message = step.ActionData;
                targetRoles = null;
            }
        }

        await sdrNotificationService.AlertAsync(
            evt.ContactId, evt.TenantId, evt.BusinessUnitId, message, targetRoles, ct);

        logger.LogInformation(
            "WorkflowStepExecutor: alerted SDR roles [{TargetRoles}] for enrollment {EnrollmentId} — '{Message}'",
            targetRoles is null ? "(none — unrouted)" : string.Join(", ", targetRoles), evt.EnrollmentId, message);
    }
    // ── WA-4 Part 2 — new this session ───────────────────────────────────────
    //
    // Mirrors ExecuteSendEmailAsync's defensive-parsing philosophy exactly:
    // one malformed step/missing data fails THIS enrollment's step with a
    // clear log line, never throws in a way that would take down
    // MassTransit's processing of every other enrollment.
    //
    // step.ActionData is a JSON blob (documented on the StepActionType enum
    // itself, see CampaignEnums.cs): {"TemplateName":"...",
    // "LanguageCode":"en_US", "BodyParameters":["...","..."]}. Property
    // names are PascalCase and case-SENSITIVE — JsonSerializer.Deserialize
    // is called below with no options, and System.Text.Json defaults to
    // case-sensitive matching. UNLIKE SendEmail's ActionData (a Guid
    // reference resolved against a DB template), WhatsApp's template content
    // is NOT looked up anywhere — it's fully specified inline in the step.
    //
    // evt.ContactWhatsAppNumber comes straight off the event (this
    // session's CampaignEnrollment.WhatsAppNumber / EnrollmentStepAdvanced
    // addition) — same ADR-004-compliant, no-lookup-at-send-time shape as
    // ContactEmail.
    private async Task ExecuteSendWhatsAppMessageAsync(
        EnrollmentStepAdvanced evt,
        WorkflowStep step,
        string tenantSlug,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(evt.ContactWhatsAppNumber))
        {
            logger.LogWarning(
                "WorkflowStepExecutor: enrollment {EnrollmentId} has no ContactWhatsAppNumber on file — " +
                "skipping SendWhatsAppMessage step {StepId}. (Enrollments created before this feature " +
                "will hit this until re-enrolled — the number was not captured at enroll time before " +
                "this change, same gap ContactEmail had before Session 3.)",
                evt.EnrollmentId, evt.StepId);
            return;
        }
        WhatsAppStepPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<WhatsAppStepPayload>(step.ActionData ?? string.Empty);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex,
                "WorkflowStepExecutor: step {StepId}'s ActionData is not valid JSON — " +
                "skipping SendWhatsAppMessage for enrollment {EnrollmentId}. ActionData: '{ActionData}'",
                evt.StepId, evt.EnrollmentId, step.ActionData);
            return;
        }
        if (payload is null
            || string.IsNullOrWhiteSpace(payload.TemplateName)
            || string.IsNullOrWhiteSpace(payload.LanguageCode))
        {
            logger.LogWarning(
                "WorkflowStepExecutor: step {StepId}'s ActionData is missing required " +
                "templateName/languageCode — skipping SendWhatsAppMessage for enrollment {EnrollmentId}",
                evt.StepId, evt.EnrollmentId);
            return;
        }
        try
        {
            var headerImageLink =
                payload.HeaderImageLink
                ?? configuration["WhatsAppGateway:DefaultHeaderImageUrl"];
            var providerMessageId = await whatsAppProvider.SendTemplateMessageAsync(
                tenantSlug,
                evt.BusinessUnitId,
                evt.ContactWhatsAppNumber!,
                payload.TemplateName,
                payload.LanguageCode,
                payload.BodyParameters ?? [],
                headerImageLink,
                ct);
            logger.LogInformation(
                "WorkflowStepExecutor: sent WhatsApp template '{TemplateName}' to {WhatsAppNumber} " +
                "for enrollment {EnrollmentId}",
                payload.TemplateName, evt.ContactWhatsAppNumber, evt.EnrollmentId);

            // WA-3/WA-4 — log this send as an Activity, same reasoning and
            // same known-open-questions as CampaignSendWorker.cs's mirror
            // of this block (system-actor UserId placeholder; Description
            // is a synthesized summary, not the literal rendered template
            // text). A failure here must not be treated as a send failure —
            // the message already went out.
            try
            {
                var bodyParameters = payload.BodyParameters ?? [];
                var body = bodyParameters.Count > 0
                    ? $"Template: {payload.TemplateName} ({payload.LanguageCode}) — params: {string.Join(", ", bodyParameters)}"
                    : $"Template: {payload.TemplateName} ({payload.LanguageCode})";

                var activity = Activity.CreateWhatsAppMessage(
                    new TenantId(evt.TenantId), evt.BusinessUnitId, RelatedEntityType.Contact,
                    evt.ContactId, WhatsAppDirection.Outbound, evt.ContactWhatsAppNumber!,
                    body, providerMessageId,
                    // System-actor convention decided — SystemActor.Id, not
                    // Guid.Empty (see SystemActor.cs for rationale; same
                    // fix applied to CampaignSendWorker.cs's mirror of this).
                    createdByUserId: SystemActor.Id);

                await activityRepository.AddAsync(activity, ct);
            }
            catch (Exception activityEx)
            {
                logger.LogError(activityEx,
                    "WorkflowStepExecutor: WhatsApp template '{TemplateName}' sent successfully to " +
                    "{WhatsAppNumber} for enrollment {EnrollmentId}, but logging the Activity record failed",
                    payload.TemplateName, evt.ContactWhatsAppNumber, evt.EnrollmentId);
            }
        }
        catch (Exception ex)
        {
            // Same swallow-and-log behavior as every other step type in
            // this consumer — a bad send must not cause MassTransit to
            // redeliver/retry the whole message indefinitely. Includes
            // WhatsAppTenantNotConfiguredException and
            // WhatsAppGatewayException — neither gets special handling
            // here (unlike SendWhatsAppMessageCommand's endpoint, which
            // surfaces them distinctly to a human waiting on an HTTP
            // response) because there's no synchronous caller here to
            // show a distinct error to — this is a fire-and-forget
            // background execution.
            logger.LogError(ex,
                "WorkflowStepExecutor: failed to send WhatsApp template '{TemplateName}' to " +
                "{WhatsAppNumber} for enrollment {EnrollmentId}",
                payload.TemplateName, evt.ContactWhatsAppNumber, evt.EnrollmentId);
        }
    }
    // ActionData payload shapes. Both are PascalCase and case-sensitive to
    // match — see the WhatsApp comment above for why (no JsonSerializerOptions
    // passed to either Deserialize call).
    private sealed record WhatsAppStepPayload(
        string? TemplateName,
        string? LanguageCode,
        List<string>? BodyParameters,
        string? HeaderImageLink);

    private sealed record AlertSdrStepPayload(
        string? Message,
        List<string>? TargetRoles);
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
// ITenantStore, ITenantConnectionResolver, IWhatsAppProvider, and the three
// stub services need to resolve, all of which are registered without
// per-request state.
// ===========================================================================

