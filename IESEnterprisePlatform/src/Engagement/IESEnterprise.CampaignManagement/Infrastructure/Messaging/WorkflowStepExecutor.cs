using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.CampaignManagement.Infrastructure.Messaging;

/// <summary>
/// Executes the concrete action declared on a WorkflowStep when an enrollment
/// advances to that step.
///
/// Trigger: EnrollmentStepAdvanced domain event, dispatched via the
/// MassTransit Transactional Outbox (ADR-005) after
/// CampaignEnrollment.AdvanceStep() + SaveChangesAsync.
///
/// Phase 1 — all action services are stubs (log-only).
/// Phase 2 — swap IEmailDispatcher stub for SendGrid/Mailchimp impl.
/// </summary>
internal sealed class WorkflowStepExecutor
    : IConsumer<DomainEventEnvelope<EnrollmentStepAdvanced>>
{
    private readonly MarketingDbContext _db;
    private readonly IEmailDispatcher _emailDispatcher;
    private readonly ISdrNotificationService _notificationService;
    private readonly IContactTagService _contactTagService;
    private readonly ILogger<WorkflowStepExecutor> _logger;

    public WorkflowStepExecutor(
        MarketingDbContext db,
        IEmailDispatcher emailDispatcher,
        ISdrNotificationService notificationService,
        IContactTagService contactTagService,
        ILogger<WorkflowStepExecutor> logger)
    {
        _db = db;
        _emailDispatcher = emailDispatcher;
        _notificationService = notificationService;
        _contactTagService = contactTagService;
        _logger = logger;
    }

    public async Task Consume(
        ConsumeContext<DomainEventEnvelope<EnrollmentStepAdvanced>> context)
    {
        var evt = context.Message.Payload;
        var ct = context.CancellationToken;

        _logger.LogInformation(
            "WorkflowStepExecutor: enrollment {EnrollmentId} advanced to step {StepId}",
            evt.CampaignEnrollmentId, evt.NewStepId);

        // Load the step — OwnsMany means steps live directly on WorkflowCampaign.
        // We query the steps table directly via the owned entity.
        var step = await _db.Set<WorkflowStep>()
            .FirstOrDefaultAsync(
                s => EF.Property<Guid>(s, "Id") == evt.NewStepId, ct);

        // Fetch the enrollment to get the ContactId
        var enrollment = await _db.Set<CampaignEnrollment>()
            .FirstOrDefaultAsync(e => EF.Property<Guid>(e, "Id") == evt.CampaignEnrollmentId, ct);
        if (enrollment is null)
        {
            _logger.LogWarning(
                "WorkflowStepExecutor: enrollment {EnrollmentId} not found - cannot execute action.",
                evt.CampaignEnrollmentId);
            return;
        }
        var contactId = enrollment.ContactId;

        if (step is null)
        {
            _logger.LogWarning(
                "WorkflowStepExecutor: step {StepId} not found — cannot execute action.",
                evt.NewStepId);
            return;
        }

        _logger.LogInformation(
            "WorkflowStepExecutor: executing action {ActionType} for step {StepId}",
            step.ActionType, evt.NewStepId);

        switch (step.ActionType)
        {
            case StepActionType.SendEmail:
                await _emailDispatcher.SendAsync(
                    contactId,
                    evt.TenantId,
                    step.ActionData,
                    ct);
                break;

            case StepActionType.AlertSDR:
                await _notificationService.AlertAsync(
                    contactId,
                    evt.TenantId,
                    step.ActionData,
                    ct);
                break;

            case StepActionType.TagContact:
                await _contactTagService.ApplyTagAsync(
                    contactId,
                    evt.TenantId,
                    step.ActionData,
                    ct);
                break;

            case StepActionType.Wait:
                // A Wait step is a structural pause — no immediate side effect.
                // The TransitionEvaluator (Phase 2) will schedule the delayed re-evaluation
                // using the duration stored in ActionData (e.g. "24" = 24 hours).
                _logger.LogInformation(
                    "WorkflowStepExecutor: Wait step {StepId} — duration '{Duration}'. " +
                    "Transition evaluation deferred to TransitionEvaluator (Phase 2).",
                    evt.NewStepId, step.ActionData ?? "unset");
                break;

            default:
                _logger.LogWarning(
                    "WorkflowStepExecutor: unknown ActionType {ActionType} on step {StepId} — skipping.",
                    step.ActionType, evt.NewStepId);
                break;
        }
    }
}