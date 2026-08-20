using IESEnterprise.CampaignManagement.Application.Commands;
using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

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
        var variantA = new EmailVariant(cmd.VariantATemplateId, cmd.VariantASplitRatio, cmd.VariantALabel);
        var campaign = SingleSendCampaign.Create(tenantId, cmd.BusinessUnitId, cmd.Name, cmd.SegmentId, variantA);

        await repo.AddAsync(campaign, ct);
        //await repo.UpdateAsync(campaign, ct);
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

internal sealed class ActivateWorkflowCampaignHandler(IWorkflowCampaignRepository repo)
    : IRequestHandler<ActivateWorkflowCampaignCommand, Unit>
{
    public async Task<Unit> Handle(ActivateWorkflowCampaignCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var campaign = await repo.FindByIdAsync(new WorkflowCampaignId(cmd.WorkflowCampaignId), tenantId, ct)
                       ?? throw new CampaignDomainException($"WorkflowCampaign '{cmd.WorkflowCampaignId}' not found.");

        campaign.Activate();
        await repo.UpdateAsync(campaign, ct);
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

        campaign.UpdateDetails(cmd.Name, cmd.ScheduledAt);  // Add UpdateDetails() to SingleSendCampaign aggregate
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

        segment.AddMembers(cmd.Members.Select(m => (m.ContactId, m.Email)));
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