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

        // Application layer resolves first step — aggregate cannot cross context boundaries
        var firstStep = campaign.Steps.OrderBy(s => s.StepOrder).FirstOrDefault()
                        ?? throw new WorkflowCampaignHasNoStepsException(cmd.WorkflowCampaignId);

        var enrollment = CampaignEnrollment.Create(
            tenantId, cmd.BusinessUnitId, cmd.WorkflowCampaignId, cmd.ContactId, firstStep.Id, firstStep.StepOrder);

        await enrollmentRepo.AddAsync(enrollment, ct);
        //await enrollmentRepo.UpdateAsync(enrollment, ct);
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
            cmd.Notes);

        // CampaignResponse is immutable — AddAsync saves and dispatches outbox.
        // CampaignResponseRecorded → MassTransit → CRM creates Lead (nurture path).
        await repo.AddAsync(response, ct);
        return response.Id.Value;
    }
}