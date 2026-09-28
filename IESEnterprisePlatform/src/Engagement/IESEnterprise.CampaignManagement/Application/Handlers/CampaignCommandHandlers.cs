using IESEnterprise.CampaignManagement.Application.Commands;
using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.CampaignManagement.Application.Handlers;

// ── Segment ───────────────────────────────────────────────────────────────────

internal sealed class CreateCampaignSegmentHandler(ICampaignSegmentRepository repo)
    : IRequestHandler<CreateCampaignSegmentCommand, Guid>
{
    public async Task<Guid> Handle(CreateCampaignSegmentCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var source = new SegmentSource((SegmentSourceType)cmd.SourceType, cmd.ExternalReferenceId);
        var segment = CampaignSegment.Create(tenantId, cmd.BusinessUnitId, cmd.Name, cmd.Description, source);

        await repo.AddAsync(segment, ct);
        //await repo.UpdateAsync(segment, ct);
        return segment.Id.Value;
    }
}

internal sealed class ArchiveCampaignSegmentHandler(ICampaignSegmentRepository repo)
    : IRequestHandler<ArchiveCampaignSegmentCommand, Unit>
{
    public async Task<Unit> Handle(ArchiveCampaignSegmentCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var segment = await repo.FindByIdAsync(new CampaignSegmentId(cmd.CampaignSegmentId), tenantId, ct)
                       ?? throw new CampaignDomainException($"CampaignSegment '{cmd.CampaignSegmentId}' not found.");

        segment.Archive();
        await repo.UpdateAsync(segment, ct);
        return Unit.Value;
    }
}

// ── SingleSend ────────────────────────────────────────────────────────────────

internal sealed class CreateSingleSendCampaignHandler(ISingleSendCampaignRepository repo)
    : IRequestHandler<CreateSingleSendCampaignCommand, Guid>
{
    public async Task<Guid> Handle(CreateSingleSendCampaignCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);

        if (!Enum.TryParse<CampaignChannel>(cmd.Channel, ignoreCase: true, out var channel))
            throw new CampaignDomainException($"'{cmd.Channel}' is not a valid campaign channel.");

        // WhatsApp campaigns carry no email variant.
        EmailVariant? variantA = channel == CampaignChannel.WhatsApp
            ? null
            : new EmailVariant(cmd.VariantATemplateId, cmd.VariantASplitRatio, cmd.VariantALabel);

        WhatsAppTemplateVariant? whatsAppTemplate = channel == CampaignChannel.WhatsApp
            ? new WhatsAppTemplateVariant(
                cmd.WhatsAppTemplateName ?? throw new CampaignDomainException("WhatsAppTemplateName is required for a WhatsApp campaign."),
                cmd.WhatsAppTemplateLanguageCode ?? throw new CampaignDomainException("WhatsAppTemplateLanguageCode is required for a WhatsApp campaign."),
                cmd.WhatsAppTemplateBodyParameters ?? [])
            : null;

        // MM-3 — null when either half is missing, not just when both are.
        // A BudgetAmount with no BudgetCurrency (or vice versa) is caller
        // error, not a valid "no budget set" state — surface it as a
        // CampaignDomainException at creation time rather than silently
        // dropping the partial value.
        CampaignBudget? budget = cmd.BudgetAmount is not null || cmd.BudgetCurrency is not null
            ? new CampaignBudget(
                cmd.BudgetAmount ?? throw new CampaignDomainException("BudgetCurrency was provided without a BudgetAmount."),
                cmd.BudgetCurrency ?? throw new CampaignDomainException("BudgetAmount was provided without a BudgetCurrency."))
            : null;

        var campaign = SingleSendCampaign.Create(
            tenantId, cmd.BusinessUnitId, cmd.Name, cmd.SegmentId, variantA, channel, whatsAppTemplate, budget);

        await repo.AddAsync(campaign, ct);
        return campaign.Id.Value;
    }
}

internal sealed class CreateAbTestCampaignHandler(ISingleSendCampaignRepository repo)
    : IRequestHandler<CreateAbTestCampaignCommand, Guid>
{
    public async Task<Guid> Handle(CreateAbTestCampaignCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var variantA = new EmailVariant(cmd.VariantATemplateId, cmd.VariantASplitRatio, cmd.VariantALabel);
        var variantB = new EmailVariant(cmd.VariantBTemplateId, cmd.VariantBSplitRatio, cmd.VariantBLabel);
        var campaign = SingleSendCampaign.CreateAbTest(
            tenantId, cmd.BusinessUnitId, cmd.Name, cmd.SegmentId, variantA, variantB);

        await repo.AddAsync(campaign, ct);
        //await repo.UpdateAsync(campaign, ct);
        return campaign.Id.Value;
    }
}

internal sealed class ScheduleSingleSendCampaignHandler(ISingleSendCampaignRepository repo)
    : IRequestHandler<ScheduleSingleSendCampaignCommand, Unit>
{
    public async Task<Unit> Handle(ScheduleSingleSendCampaignCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new SingleSendCampaignId(cmd.SingleSendCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"SingleSendCampaign '{cmd.SingleSendCampaignId}' not found.");

        campaign.Schedule(cmd.ScheduledAt);
        await repo.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

internal sealed class MarkCampaignSentHandler(ISingleSendCampaignRepository repo)
    : IRequestHandler<MarkCampaignSentCommand, Unit>
{
    public async Task<Unit> Handle(MarkCampaignSentCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new SingleSendCampaignId(cmd.SingleSendCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"SingleSendCampaign '{cmd.SingleSendCampaignId}' not found.");

        campaign.MarkSent();
        await repo.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

internal sealed class CompleteSingleSendCampaignHandler(ISingleSendCampaignRepository repo)
    : IRequestHandler<CompleteSingleSendCampaignCommand, Unit>
{
    public async Task<Unit> Handle(CompleteSingleSendCampaignCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new SingleSendCampaignId(cmd.SingleSendCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"SingleSendCampaign '{cmd.SingleSendCampaignId}' not found.");

        campaign.Complete();
        await repo.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

internal sealed class SelectWinningVariantHandler(ISingleSendCampaignRepository repo)
    : IRequestHandler<SelectWinningVariantCommand, Unit>
{
    public async Task<Unit> Handle(SelectWinningVariantCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new SingleSendCampaignId(cmd.SingleSendCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"SingleSendCampaign '{cmd.SingleSendCampaignId}' not found.");

        campaign.SelectWinningVariant(cmd.WinningLabel);
        await repo.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

// ── Workflow ──────────────────────────────────────────────────────────────────

internal sealed class CreateWorkflowCampaignHandler(IWorkflowCampaignRepository repo)
    : IRequestHandler<CreateWorkflowCampaignCommand, Guid>
{
    public async Task<Guid> Handle(CreateWorkflowCampaignCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        CampaignBudget? budget = cmd.BudgetAmount.HasValue && cmd.BudgetCurrency is not null
            ? new CampaignBudget(cmd.BudgetAmount.Value, cmd.BudgetCurrency)
            : null;

        var campaign = WorkflowCampaign.Create(
            tenantId, cmd.BusinessUnitId, cmd.Name, cmd.Description, cmd.SegmentId, budget);

        await repo.AddAsync(campaign, ct);
        //await repo.UpdateAsync(campaign, ct);
        return campaign.Id.Value;
    }
}

internal sealed class AddWorkflowStepHandler(IWorkflowCampaignRepository repo)
    : IRequestHandler<AddWorkflowStepCommand, Guid>
{
    public async Task<Guid> Handle(AddWorkflowStepCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new WorkflowCampaignId(cmd.WorkflowCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"WorkflowCampaign '{cmd.WorkflowCampaignId}' not found.");

        var stepId = campaign.AddStep(cmd.Label, (StepActionType)cmd.ActionType, cmd.Order, cmd.ActionData);
        await repo.UpdateAsync(campaign, ct);
        return stepId.Value;
    }
}



internal sealed class AddWorkflowTransitionHandler(IWorkflowCampaignRepository repo)
    : IRequestHandler<AddWorkflowTransitionCommand, Guid>
{
    public async Task<Guid> Handle(AddWorkflowTransitionCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new WorkflowCampaignId(cmd.WorkflowCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"WorkflowCampaign '{cmd.WorkflowCampaignId}' not found.");

        var transitionId = campaign.AddTransition(
            new StepId(cmd.FromStepId),
            new StepId(cmd.ToStepId),
            (ConditionType)cmd.ConditionType);

        await repo.UpdateAsync(campaign, ct);
        return transitionId.Value;
    }
}

internal sealed class RemoveWorkflowStepHandler(IWorkflowCampaignRepository repo)
    : IRequestHandler<RemoveWorkflowStepCommand, Unit>
{
    public async Task<Unit> Handle(RemoveWorkflowStepCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new WorkflowCampaignId(cmd.WorkflowCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"WorkflowCampaign '{cmd.WorkflowCampaignId}' not found.");

        campaign.RemoveStep(new StepId(cmd.StepId));
        await repo.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}


internal sealed class ActivateWorkflowCampaignHandler(
    IWorkflowCampaignRepository campaignRepo,
    ICampaignSegmentRepository segmentRepo,
    ICampaignEnrollmentRepository enrollmentRepo,
    ILogger<ActivateWorkflowCampaignHandler> logger)
    : IRequestHandler<ActivateWorkflowCampaignCommand, Unit>
{
    public async Task<Unit> Handle(ActivateWorkflowCampaignCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await campaignRepo.FindByIdAsync(new WorkflowCampaignId(cmd.WorkflowCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"WorkflowCampaign '{cmd.WorkflowCampaignId}' not found.");

        // Activate() itself already guards against double-activation
        // (throws WorkflowCampaignNotDraftException if not Draft) and an
        // empty workflow (throws WorkflowCampaignHasNoStepsException if no
        // steps exist) — both checks run BEFORE this method reaches the
        // enrollment loop below, so re-activating an already-Active
        // campaign can never double-enroll everyone a second time.
        campaign.Activate();
        await campaignRepo.UpdateAsync(campaign, ct);

        // ── NEW — auto-enroll every segment member ──────────────────────
        // Previously this handler only flipped status; nothing enrolled
        // anyone. Mirrors EnrollContactHandler's exact enrollment-building
        // logic (same first-step selection, same CampaignEnrollment.Create
        // call shape) rather than re-dispatching EnrollContactCommand once
        // per member — same bounded context, same transaction-adjacent
        // operation, no reason to pay N separate MediatR round-trips.
        var segment = await segmentRepo.FindByIdAsync(new CampaignSegmentId(campaign.SegmentId), tenantId, ct);
        if (segment is null)
        {
            // Not a hard failure — the campaign is still validly Active,
            // just with nobody enrolled yet. A segment being missing/deleted
            // between workflow creation and activation is an edge case, not
            // something that should block activation itself from succeeding.
            logger.LogWarning(
                "ActivateWorkflowCampaignHandler: segment {SegmentId} not found for workflow " +
                "{WorkflowCampaignId} — campaign activated with zero auto-enrollments.",
                campaign.SegmentId, campaign.Id.Value);
            return Unit.Value;
        }

        if (segment.Members.Count == 0)
        {
            logger.LogInformation(
                "ActivateWorkflowCampaignHandler: segment {SegmentId} has no members — " +
                "workflow {WorkflowCampaignId} activated with zero auto-enrollments.",
                segment.Id.Value, campaign.Id.Value);
            return Unit.Value;
        }

        // Guaranteed non-null: Activate() above already threw if _steps was
        // empty, so this can never be the null branch in practice — the
        // ?? is defensive, not reachable.
        var firstStep = campaign.Steps.OrderBy(s => s.StepOrder).FirstOrDefault()
                        ?? throw new WorkflowCampaignHasNoStepsException(cmd.WorkflowCampaignId);

        var enrolledCount = 0;
        foreach (var member in segment.Members)
        {
            // ASSUMED — SegmentMember.ContactId / .Email / .WhatsAppNumber
            // property names. Inferred from CampaignSegment.AddMembers'
            // SegmentMember.Create(m.ContactId, m.Email, m.WhatsAppNumber)
            // call (CampaignAggregates.cs) — I have not seen SegmentMember's
            // own class declaration directly. If these property names don't
            // match exactly, this is the one spot to fix.
            var enrollment = CampaignEnrollment.Create(
                tenantId, campaign.BusinessUnitId, campaign.Id.Value,
                member.ContactId, firstStep.Id, firstStep.StepOrder,
                member.Email, member.WhatsAppNumber);

            await enrollmentRepo.AddAsync(enrollment, ct);
            enrolledCount++;
        }

        logger.LogInformation(
            "ActivateWorkflowCampaignHandler: auto-enrolled {EnrolledCount} member(s) from segment " +
            "{SegmentId} into workflow {WorkflowCampaignId}.",
            enrolledCount, segment.Id.Value, campaign.Id.Value);

        return Unit.Value;
    }
}

internal sealed class PauseWorkflowCampaignHandler(IWorkflowCampaignRepository repo)
    : IRequestHandler<PauseWorkflowCampaignCommand, Unit>
{
    public async Task<Unit> Handle(PauseWorkflowCampaignCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new WorkflowCampaignId(cmd.WorkflowCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"WorkflowCampaign '{cmd.WorkflowCampaignId}' not found.");

        campaign.Pause();
        await repo.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

internal sealed class CompleteWorkflowCampaignHandler(IWorkflowCampaignRepository repo)
    : IRequestHandler<CompleteWorkflowCampaignCommand, Unit>
{
    public async Task<Unit> Handle(CompleteWorkflowCampaignCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new WorkflowCampaignId(cmd.WorkflowCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"WorkflowCampaign '{cmd.WorkflowCampaignId}' not found.");

        campaign.Complete();
        await repo.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

// ── Enrollment ────────────────────────────────────────────────────────────────

internal sealed class EnrollContactHandler(
    IWorkflowCampaignRepository campaignRepo,
    ICampaignEnrollmentRepository enrollmentRepo)
    : IRequestHandler<EnrollContactCommand, Guid>
{
    public async Task<Guid> Handle(EnrollContactCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await campaignRepo.FindByIdAsync(new WorkflowCampaignId(cmd.WorkflowCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"WorkflowCampaign '{cmd.WorkflowCampaignId}' not found.");

        if (campaign.Status != WorkflowStatus.Active)
            throw new WorkflowCampaignNotActiveException(cmd.WorkflowCampaignId);

        var firstStep = campaign.Steps.OrderBy(s => s.StepOrder).FirstOrDefault()
                        ?? throw new WorkflowCampaignHasNoStepsException(cmd.WorkflowCampaignId);

        // ContactEmail is denormalized at enroll time so downstream step
        // executors (e.g. SmtpEmailDispatcher) can send without a
        // cross-context lookup per step execution (ADR-004 compliance).
        var enrollment = CampaignEnrollment.Create(
            tenantId, cmd.BusinessUnitId, cmd.WorkflowCampaignId, cmd.ContactId, firstStep.Id, firstStep.StepOrder, cmd.ContactEmail);

        await enrollmentRepo.AddAsync(enrollment, ct);
        return enrollment.Id.Value;
    }
}

internal sealed class AdvanceEnrollmentStepHandler(ICampaignEnrollmentRepository repo)
    : IRequestHandler<AdvanceEnrollmentStepCommand, Unit>
{
    public async Task<Unit> Handle(AdvanceEnrollmentStepCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var enrollment = await repo.FindByIdAsync(new CampaignEnrollmentId(cmd.CampaignEnrollmentId), tenantId, ct)
                         ?? throw new CampaignDomainException($"Enrollment '{cmd.CampaignEnrollmentId}' not found.");

        enrollment.AdvanceStep(new StepId(cmd.NextStepId));
        await repo.UpdateAsync(enrollment, ct);
        return Unit.Value;
    }
}


internal sealed class ExitEnrollmentHandler(ICampaignEnrollmentRepository repo)
    : IRequestHandler<ExitEnrollmentCommand, Unit>
{
    public async Task<Unit> Handle(ExitEnrollmentCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var enrollment = await repo.FindByIdAsync(new CampaignEnrollmentId(cmd.CampaignEnrollmentId), tenantId, ct)
                         ?? throw new CampaignDomainException($"Enrollment '{cmd.CampaignEnrollmentId}' not found.");

        enrollment.Exit(cmd.Reason);
        await repo.UpdateAsync(enrollment, ct);
        return Unit.Value;
    }
}

// ── Response ──────────────────────────────────────────────────────────────────

internal sealed class RecordCampaignResponseHandler(ICampaignResponseRepository repo)
    : IRequestHandler<RecordCampaignResponseCommand, Guid>
{
    public async Task<Guid> Handle(RecordCampaignResponseCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var response = CampaignResponse.Record(
            tenantId,
            cmd.BusinessUnitId,
            cmd.CampaignId,
            cmd.ContactId,
            (ResponseType)cmd.ResponseType,
            cmd.Notes,
            // ASSUMED: RecordCampaignResponseCommand needs a matching
            // `string? CampaignName = null` property added (mirrors
            // ApiClient.cs's RecordCampaignResponseRequest, which already has
            // it). This file only declares the handler, not the command
            // record itself — I don't have the file that declares it, so
            // this line will not compile until that field is added there.
            // See the accompanying note for the exact record to add/extend.
            cmd.CampaignName);

        // CampaignResponse is immutable — AddAsync saves and dispatches outbox.
        // CampaignResponseRecorded → MassTransit → CRM creates Lead (nurture path).
        await repo.AddAsync(response, ct);
        return response.Id.Value;
    }
}
// ── Workflow — Resume ─────────────────────────────────────────────────────────

internal sealed class ResumeWorkflowCampaignHandler(IWorkflowCampaignRepository repo)
    : IRequestHandler<ResumeWorkflowCampaignCommand, Unit>
{
    public async Task<Unit> Handle(ResumeWorkflowCampaignCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new WorkflowCampaignId(cmd.WorkflowCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"WorkflowCampaign '{cmd.WorkflowCampaignId}' not found.");

        campaign.Resume();   // Add Resume() to WorkflowCampaign aggregate — see note below
        await repo.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

// ── Workflow — Delete (Draft only) ────────────────────────────────────────────

internal sealed class DeleteWorkflowCampaignHandler(IWorkflowCampaignRepository repo)
    : IRequestHandler<DeleteWorkflowCampaignCommand, Unit>
{
    public async Task<Unit> Handle(DeleteWorkflowCampaignCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new WorkflowCampaignId(cmd.WorkflowCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"WorkflowCampaign '{cmd.WorkflowCampaignId}' not found.");

        if (campaign.Status != WorkflowStatus.Draft)
            throw new CampaignDomainException("Only Draft campaigns can be deleted.");

        await repo.DeleteAsync(campaign, ct);   // Add DeleteAsync to IWorkflowCampaignRepository — see note below
        return Unit.Value;
    }
}

// ── SingleSend — Cancel ───────────────────────────────────────────────────────

internal sealed class CancelSingleSendCampaignHandler(ISingleSendCampaignRepository repo)
    : IRequestHandler<CancelSingleSendCampaignCommand, Unit>
{
    public async Task<Unit> Handle(CancelSingleSendCampaignCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new SingleSendCampaignId(cmd.SingleSendCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"SingleSendCampaign '{cmd.SingleSendCampaignId}' not found.");

        campaign.Cancel();   // Add Cancel() to SingleSendCampaign aggregate — see note below
        await repo.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

// ── SingleSend — Delete (Draft only) ─────────────────────────────────────────

internal sealed class DeleteSingleSendCampaignHandler(ISingleSendCampaignRepository repo)
    : IRequestHandler<DeleteSingleSendCampaignCommand, Unit>
{
    public async Task<Unit> Handle(DeleteSingleSendCampaignCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new SingleSendCampaignId(cmd.SingleSendCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"SingleSendCampaign '{cmd.SingleSendCampaignId}' not found.");

        if (campaign.Status != SingleSendStatus.Draft)
            throw new CampaignDomainException("Only Draft campaigns can be deleted.");

        await repo.DeleteAsync(campaign, ct);   // Add DeleteAsync to ISingleSendCampaignRepository — see note below
        return Unit.Value;
    }
}

// ── SingleSend — Update (name + scheduledAt) ──────────────────────────────────

internal sealed class UpdateSingleSendCampaignHandler(ISingleSendCampaignRepository repo)
    : IRequestHandler<UpdateSingleSendCampaignCommand, Unit>
{
    public async Task<Unit> Handle(UpdateSingleSendCampaignCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new SingleSendCampaignId(cmd.SingleSendCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"SingleSendCampaign '{cmd.SingleSendCampaignId}' not found.");

        // MM-3 — same partial-value guard as CreateSingleSendCampaignHandler above.
        CampaignBudget? budget = cmd.BudgetAmount is not null || cmd.BudgetCurrency is not null
            ? new CampaignBudget(
                cmd.BudgetAmount ?? throw new CampaignDomainException("BudgetCurrency was provided without a BudgetAmount."),
                cmd.BudgetCurrency ?? throw new CampaignDomainException("BudgetAmount was provided without a BudgetCurrency."))
            : null;

        campaign.UpdateDetails(cmd.Name, cmd.ScheduledAt, budget);
        await repo.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

// ── Segment — Rename ──────────────────────────────────────────────────────────

internal sealed class RenameCampaignSegmentHandler(ICampaignSegmentRepository repo)
    : IRequestHandler<RenameCampaignSegmentCommand, Unit>
{
    public async Task<Unit> Handle(RenameCampaignSegmentCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var segment = await repo.FindByIdAsync(new CampaignSegmentId(cmd.CampaignSegmentId), tenantId, ct)
                      ?? throw new CampaignDomainException($"CampaignSegment '{cmd.CampaignSegmentId}' not found.");

        segment.Rename(cmd.NewName);   // Add Rename() to CampaignSegment aggregate
        await repo.UpdateAsync(segment, ct);
        return Unit.Value;
    }
}

// ── Segment — Unarchive ───────────────────────────────────────────────────────

internal sealed class UnarchiveCampaignSegmentHandler(ICampaignSegmentRepository repo)
    : IRequestHandler<UnarchiveCampaignSegmentCommand, Unit>
{
    public async Task<Unit> Handle(UnarchiveCampaignSegmentCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var segment = await repo.FindByIdAsync(new CampaignSegmentId(cmd.CampaignSegmentId), tenantId, ct)
                      ?? throw new CampaignDomainException($"CampaignSegment '{cmd.CampaignSegmentId}' not found.");

        segment.Unarchive();   // Add Unarchive() to CampaignSegment aggregate
        await repo.UpdateAsync(segment, ct);
        return Unit.Value;
    }
}

// =============================================================================
// DOMAIN AGGREGATE CHANGES REQUIRED
// These cannot be implemented from this layer — upload the aggregate file
// and I will write the domain methods.
//
// WorkflowCampaign aggregate needs:
//   public void Resume()   — validates Status == Paused, sets Status = Active
//
// SingleSendCampaign aggregate needs:
//   public void Cancel()          — validates Status == Scheduled, sets Status = Draft
//   public void UpdateDetails(string name, DateTimeOffset? scheduledAt)
//                                 — validates Status is Draft or Scheduled
//
// CampaignSegment aggregate needs:
//   public void Rename(string newName)   — validates name not empty
//   public void Unarchive()              — validates IsArchived == true
//
// Repository interfaces need:
//   IWorkflowCampaignRepository:   Task DeleteAsync(WorkflowCampaign campaign, CancellationToken ct)
//   ISingleSendCampaignRepository: Task DeleteAsync(SingleSendCampaign campaign, CancellationToken ct)
//
// Query handler needed (new file or appended to CampaignQueryHandlers.cs):
//   GetSingleSendCampaignHandler : IRequestHandler<GetSingleSendCampaignQuery, SingleSendCampaignDetailDto?>
//   — loads SingleSendCampaign by Id, maps to SingleSendCampaignDetailDto
//   — SegmentName requires a join to CampaignSegments or a second query

// ── EmailTemplate ─────────────────────────────────────────────────────────────

internal sealed class CreateEmailTemplateHandler(IEmailTemplateRepository repo)
    : IRequestHandler<CreateEmailTemplateCommand, Guid>
{
    public async Task<Guid> Handle(CreateEmailTemplateCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var template = EmailTemplate.Create(
            tenantId, cmd.BusinessUnitId, cmd.Name, cmd.Subject, cmd.HtmlBody, cmd.PlainTextFallback);

        await repo.AddAsync(template, ct);
        return template.Id.Value;
    }
}

internal sealed class UpdateEmailTemplateHandler(IEmailTemplateRepository repo)
    : IRequestHandler<UpdateEmailTemplateCommand, Unit>
{
    public async Task<Unit> Handle(UpdateEmailTemplateCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var template = await repo.FindByIdAsync(new EmailTemplateId(cmd.TemplateId), tenantId, ct)
                       ?? throw new CampaignDomainException($"EmailTemplate '{cmd.TemplateId}' not found.");

        template.Update(cmd.Name, cmd.Subject, cmd.HtmlBody, cmd.PlainTextFallback);
        await repo.UpdateAsync(template, ct);
        return Unit.Value;
    }
}

internal sealed class ArchiveEmailTemplateHandler(IEmailTemplateRepository repo)
    : IRequestHandler<ArchiveEmailTemplateCommand, Unit>
{
    public async Task<Unit> Handle(ArchiveEmailTemplateCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var template = await repo.FindByIdAsync(new EmailTemplateId(cmd.TemplateId), tenantId, ct)
                       ?? throw new CampaignDomainException($"EmailTemplate '{cmd.TemplateId}' not found.");

        template.Archive();
        await repo.UpdateAsync(template, ct);
        return Unit.Value;
    }
}

internal sealed class UnarchiveEmailTemplateHandler(IEmailTemplateRepository repo)
    : IRequestHandler<UnarchiveEmailTemplateCommand, Unit>
{
    public async Task<Unit> Handle(UnarchiveEmailTemplateCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var template = await repo.FindByIdAsync(new EmailTemplateId(cmd.TemplateId), tenantId, ct)
                       ?? throw new CampaignDomainException($"EmailTemplate '{cmd.TemplateId}' not found.");

        template.Unarchive();
        await repo.UpdateAsync(template, ct);
        return Unit.Value;
    }
}

// ── Segment Members ────────────────────────────────────────────────────────────

internal sealed class AddSegmentMembersHandler(ICampaignSegmentRepository repo)
    : IRequestHandler<AddSegmentMembersCommand, Unit>
{
    public async Task<Unit> Handle(AddSegmentMembersCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var segment = await repo.FindByIdAsync(new CampaignSegmentId(cmd.CampaignSegmentId), tenantId, ct)
                     ?? throw new CampaignDomainException($"CampaignSegment '{cmd.CampaignSegmentId}' not found.");

        segment.AddMembers(cmd.Members.Select(m => (m.ContactId, m.Email, m.WhatsAppNumber)));
        await repo.UpdateAsync(segment, ct);
        return Unit.Value;
    }
}

internal sealed class RemoveSegmentMemberHandler(ICampaignSegmentRepository repo)
    : IRequestHandler<RemoveSegmentMemberCommand, Unit>
{
    public async Task<Unit> Handle(RemoveSegmentMemberCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var segment = await repo.FindByIdAsync(new CampaignSegmentId(cmd.CampaignSegmentId), tenantId, ct)
                     ?? throw new CampaignDomainException($"CampaignSegment '{cmd.CampaignSegmentId}' not found.");

        segment.RemoveMember(cmd.ContactId);
        await repo.UpdateAsync(segment, ct);
        return Unit.Value;
    }
}


// ── SDR Notifications (Option B — per-user read tracking) ───────────────────
// ADD to CampaignQueryHandlers.cs / CampaignCommandHandlers.cs (whichever
// this project keeps queries vs. commands in — not confirmed, presented
// standalone; merge rather than creating a genuinely new file if that would
// collide with existing handler-file naming).

internal sealed class GetMySdrNotificationsHandler(ISdrNotificationRepository repo)
    : IRequestHandler<GetMySdrNotificationsQuery, IReadOnlyList<SdrNotificationDto>>
{
    public async Task<IReadOnlyList<SdrNotificationDto>> Handle(
        GetMySdrNotificationsQuery query, CancellationToken ct)
    {
        var items = await repo.ListForUserAsync(
            query.TenantId, query.BusinessUnitId, query.UserId, query.UserRoles, ct);

        return items
            .Select(i => new SdrNotificationDto(i.SdrNotificationId, i.ContactId, i.Message, i.CreatedAt, i.IsRead))
            .ToList();
    }
}

internal sealed class GetUnreadSdrNotificationCountHandler(ISdrNotificationRepository repo)
    : IRequestHandler<GetUnreadSdrNotificationCountQuery, int>
{
    public Task<int> Handle(GetUnreadSdrNotificationCountQuery query, CancellationToken ct) =>
        repo.GetUnreadCountForUserAsync(query.TenantId, query.BusinessUnitId, query.UserId, query.UserRoles, ct);
}

internal sealed class MarkSdrNotificationReadHandler(ISdrNotificationRepository repo)
    : IRequestHandler<MarkSdrNotificationReadCommand, Unit>
{
    public async Task<Unit> Handle(MarkSdrNotificationReadCommand cmd, CancellationToken ct)
    {
        await repo.MarkReadAsync(cmd.TenantId, cmd.SdrNotificationId, cmd.UserId, ct);
        return Unit.Value;
    }
}