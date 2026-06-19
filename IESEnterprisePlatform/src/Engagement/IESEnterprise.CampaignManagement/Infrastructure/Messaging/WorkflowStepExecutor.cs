// 1. IConsumer<EnrollmentStepAdvanced> — NOT IConsumer<DomainEventEnvelope<T>>.
//    Confirmed by CampaignResponseRecordedPublisher.cs doc comment: events in
//    this codebase are published RAW, not wrapped. context.Message IS the event.
//
// 2. No db.CampaignSteps DbSet exists. MarketingDbContext only exposes
//    CampaignSegments, SingleSendCampaigns, WorkflowCampaigns,
//    CampaignEnrollments, CampaignResponses. WorkflowStep is an owned entity
//    reached only via WorkflowCampaigns.Include(w => w.Steps), then
//    WorkflowCampaign.FindStep(StepId) — which already exists on the
//    aggregate (CampaignAggregates.cs line ~317).
//
// 3. CancellationToken comes from the Consume method's own cancellationToken
//    parameter via context.CancellationToken — used correctly below, the
//    previous version mis-threaded a CancellationToken where a Guid was needed.
//
// 4. StepActionType real values (CampaignEnums.cs): SendEmail, AlertSDR,
//    TagContact, Wait — note AlertSDR is all-caps "SDR", not "AlertSdr".

using IESEnterprise.CampaignManagement.Application.Ports;
using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.CampaignManagement.Infrastructure.Messaging;

public sealed class WorkflowStepExecutor(
    MarketingDbContext db,
    IEmailDispatcher emailDispatcher,
    ISdrNotificationService sdrNotificationService,
    IContactTagService contactTagService,
    ILogger<WorkflowStepExecutor> logger)
    : IConsumer<EnrollmentStepAdvanced>
{
    public async Task Consume(ConsumeContext<EnrollmentStepAdvanced> context)
    {
        var evt = context.Message;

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
                    evt.ContactId, evt.BusinessUnitId, evt.TenantId, step.ActionData, context.CancellationToken);
                break;

            case StepActionType.TagContact:
                await contactTagService.ApplyTagAsync(
                    evt.ContactId, evt.TenantId, step.ActionData, context.CancellationToken);
                break;

            case StepActionType.Wait:
                // Phase 1: log only. Phase 2: schedule delayed re-evaluation
                // via context.SchedulePublish — requires a delayed message
                // scheduler (Quartz or in-memory) not yet in the locked stack.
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
}

// ===========================================================================
// PUBLISHING — EnrollmentStepAdvanced needs its own publisher, exactly
// mirroring CampaignResponseRecordedPublisher.cs. The domain event is raised
// on the aggregate (CampaignAggregates.cs — AdvanceStep() and Create()) but
// something must call IPublishEndpoint.Publish() after SaveChanges.
//
// CHECK: how does CampaignResponseRecorded actually get from
// "RaiseDomainEvent on the aggregate" to "MassTransit publish"? The
// CampaignResponseRecordedPublisher class only HAS a PublishAsync method —
// something must call it. Per rule 5.8, the repository's AddAsync calls
// the OUTBOX dispatcher (IOutboxDispatcher / CampaignOutboxDispatcher),
// not this publisher directly. This means CampaignResponseRecordedPublisher
// is likely invoked BY the outbox dispatcher or by a consumer that picks up
// outbox messages and republishes via MassTransit.
//
// REQUIRED FOLLOW-UP — before this consumer will ever fire, confirm:
//   1. Does CampaignOutboxDispatcher.DispatchAsync publish EVERY domain
//      event type generically via IPublishEndpoint, OR does it only know
//      about specific named event types (CampaignResponseRecorded)?
//   2. If generic — EnrollmentStepAdvanced will reach this consumer
//      automatically once raised on the aggregate, no extra wiring needed.
//   3. If specific/named — a new dispatch case or a dedicated publisher
//      (EnrollmentStepAdvancedPublisher, same shape as
//      CampaignResponseRecordedPublisher) must be added and invoked
//      explicitly wherever CampaignResponseRecordedPublisher is invoked.
//
// This file does not guess at that wiring — upload CampaignOutboxDispatcher.cs
// to confirm before assuming this consumer will actually receive messages.

// ===========================================================================
// REGISTRATION — add to CampaignManagementExtensions.cs / AppHost consumer
// registration, alongside the existing CampaignResponseRecordedConsumer:
//
//     x.AddConsumer<WorkflowStepExecutor>();
// ===========================================================================