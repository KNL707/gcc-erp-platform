using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.CampaignManagement.Application.Commands;

// ── CreateWorkflowCampaignCommand ─────────────────────────────────────────────

[Permission("Campaign:Create")]
public sealed record CreateWorkflowCampaignCommand(
    Guid    TenantId,
    Guid    BusinessUnitId,
    string  Name,
    Guid    SegmentId,
    string? Description     = null,
    decimal? BudgetAmount   = null,
    string?  BudgetCurrency = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateWorkflowCampaignHandler(
    IWorkflowCampaignRepository campaignRepository)
    : ICommandHandler<CreateWorkflowCampaignCommand, Guid>
{
    public async Task<Guid> Handle(CreateWorkflowCampaignCommand command, CancellationToken ct)
    {
        var tenantId  = new TenantId(command.TenantId);
        var segmentId = new CampaignSegmentId(command.SegmentId);

        CampaignBudget? budget = null;
        if (command.BudgetAmount.HasValue && !string.IsNullOrWhiteSpace(command.BudgetCurrency))
            budget = new CampaignBudget(command.BudgetAmount.Value, command.BudgetCurrency);

        var campaign = WorkflowCampaign.Create(
            tenantId, command.BusinessUnitId,
            command.Name, segmentId,
            command.Description, budget);

        await campaignRepository.AddAsync(campaign, ct);
        return campaign.Id.Value;
    }
}

// ── AddWorkflowStepCommand ────────────────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record AddWorkflowStepCommand(
    Guid    TenantId,
    Guid    BusinessUnitId,
    Guid    CampaignId,
    string  StepName,
    string  ActionType,         // "SendEmail" | "SendSms" | "AddTag" | "Wait"
    Guid?   EmailTemplateId = null,
    Guid?   SmsTemplateId   = null,
    string? TagName         = null,
    int?    DelayHours      = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AddWorkflowStepHandler(
    IWorkflowCampaignRepository campaignRepository)
    : ICommandHandler<AddWorkflowStepCommand, Guid>
{
    public async Task<Guid> Handle(AddWorkflowStepCommand command, CancellationToken ct)
    {
        if (!Enum.TryParse<StepActionType>(command.ActionType, ignoreCase: true, out var actionType))
            throw new CampaignDomainException($"Unknown StepActionType '{command.ActionType}'.");

        var tenantId   = new TenantId(command.TenantId);
        var campaignId = new WorkflowCampaignId(command.CampaignId);

        var campaign = await campaignRepository.FindByIdAsync(campaignId, tenantId, ct)
            ?? throw new CampaignNotFoundException(campaignId.Value);

        var step = campaign.AddStep(
            command.StepName, actionType,
            command.EmailTemplateId, command.SmsTemplateId,
            command.TagName, command.DelayHours);

        await campaignRepository.UpdateAsync(campaign, ct);
        return step.Id.Value;
    }
}

// ── AddWorkflowTransitionCommand ──────────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record AddWorkflowTransitionCommand(
    Guid   TenantId,
    Guid   BusinessUnitId,
    Guid   CampaignId,
    Guid   FromStepId,
    Guid   ToStepId,
    string Condition) : ICommand, IBusinessUnitScoped   // "Default" | "LinkClicked" | ...
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AddWorkflowTransitionHandler(
    IWorkflowCampaignRepository campaignRepository)
    : ICommandHandler<AddWorkflowTransitionCommand>
{
    public async Task<Unit> Handle(AddWorkflowTransitionCommand command, CancellationToken ct)
    {
        if (!Enum.TryParse<ConditionType>(command.Condition, ignoreCase: true, out var condition))
            throw new CampaignDomainException($"Unknown ConditionType '{command.Condition}'.");

        var tenantId   = new TenantId(command.TenantId);
        var campaignId = new WorkflowCampaignId(command.CampaignId);

        var campaign = await campaignRepository.FindByIdAsync(campaignId, tenantId, ct)
            ?? throw new CampaignNotFoundException(campaignId.Value);

        campaign.AddTransition(
            new StepId(command.FromStepId),
            new StepId(command.ToStepId),
            condition);

        await campaignRepository.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

// ── ActivateWorkflowCampaignCommand ───────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record ActivateWorkflowCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ActivateWorkflowCampaignHandler(
    IWorkflowCampaignRepository campaignRepository)
    : ICommandHandler<ActivateWorkflowCampaignCommand>
{
    public async Task<Unit> Handle(ActivateWorkflowCampaignCommand command, CancellationToken ct)
    {
        var tenantId   = new TenantId(command.TenantId);
        var campaignId = new WorkflowCampaignId(command.CampaignId);

        var campaign = await campaignRepository.FindByIdAsync(campaignId, tenantId, ct)
            ?? throw new CampaignNotFoundException(campaignId.Value);

        campaign.Activate();
        await campaignRepository.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

// ── PauseWorkflowCampaignCommand ──────────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record PauseWorkflowCampaignCommand(
    Guid   TenantId,
    Guid   BusinessUnitId,
    Guid   CampaignId,
    string Reason) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class PauseWorkflowCampaignHandler(
    IWorkflowCampaignRepository campaignRepository)
    : ICommandHandler<PauseWorkflowCampaignCommand>
{
    public async Task<Unit> Handle(PauseWorkflowCampaignCommand command, CancellationToken ct)
    {
        var tenantId   = new TenantId(command.TenantId);
        var campaignId = new WorkflowCampaignId(command.CampaignId);

        var campaign = await campaignRepository.FindByIdAsync(campaignId, tenantId, ct)
            ?? throw new CampaignNotFoundException(campaignId.Value);

        campaign.Pause(command.Reason);
        await campaignRepository.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

// ── CompleteWorkflowCampaignCommand ───────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record CompleteWorkflowCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CompleteWorkflowCampaignHandler(
    IWorkflowCampaignRepository campaignRepository)
    : ICommandHandler<CompleteWorkflowCampaignCommand>
{
    public async Task<Unit> Handle(CompleteWorkflowCampaignCommand command, CancellationToken ct)
    {
        var tenantId   = new TenantId(command.TenantId);
        var campaignId = new WorkflowCampaignId(command.CampaignId);

        var campaign = await campaignRepository.FindByIdAsync(campaignId, tenantId, ct)
            ?? throw new CampaignNotFoundException(campaignId.Value);

        campaign.Complete();
        await campaignRepository.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

// ── EnrollContactCommand ──────────────────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record EnrollContactCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId,
    Guid ContactId) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class EnrollContactHandler(
    IWorkflowCampaignRepository   campaignRepository,
    ICampaignEnrollmentRepository enrollmentRepository)
    : ICommandHandler<EnrollContactCommand, Guid>
{
    public async Task<Guid> Handle(EnrollContactCommand command, CancellationToken ct)
    {
        var tenantId   = new TenantId(command.TenantId);
        var campaignId = new WorkflowCampaignId(command.WorkflowCampaignId);

        var campaign = await campaignRepository.FindByIdAsync(campaignId, tenantId, ct)
            ?? throw new CampaignNotFoundException(campaignId.Value);

        if (!campaign.IsAcceptingEnrollments())
            throw new CampaignDomainException(
                $"Campaign '{campaign.Name}' is not accepting enrollments in its current status.");

        // Prevent duplicate active enrollment for same contact+campaign
        var existing = await enrollmentRepository.FindActiveByContactAsync(
            campaignId, command.ContactId, tenantId, ct);

        if (existing is not null)
            throw new CampaignDomainException(
                $"Contact '{command.ContactId}' is already actively enrolled in campaign '{campaign.Name}'.");

        var enrollment = CampaignEnrollment.Create(
            tenantId, command.BusinessUnitId,
            campaignId, command.ContactId);

        await enrollmentRepository.AddAsync(enrollment, ct);
        return enrollment.Id.Value;
    }
}

// ── AdvanceEnrollmentStepCommand ──────────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record AdvanceEnrollmentStepCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid EnrollmentId,
    Guid NextStepId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AdvanceEnrollmentStepHandler(
    ICampaignEnrollmentRepository enrollmentRepository)
    : ICommandHandler<AdvanceEnrollmentStepCommand>
{
    public async Task<Unit> Handle(AdvanceEnrollmentStepCommand command, CancellationToken ct)
    {
        var tenantId     = new TenantId(command.TenantId);
        var enrollmentId = new CampaignEnrollmentId(command.EnrollmentId);

        var enrollment = await enrollmentRepository.FindByIdAsync(enrollmentId, tenantId, ct)
            ?? throw new CampaignEnrollmentNotFoundException(enrollmentId.Value);

        enrollment.AdvanceStep(new StepId(command.NextStepId));
        await enrollmentRepository.UpdateAsync(enrollment, ct);
        return Unit.Value;
    }
}

// ── ExitEnrollmentCommand ─────────────────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record ExitEnrollmentCommand(
    Guid   TenantId,
    Guid   BusinessUnitId,
    Guid   EnrollmentId,
    string Reason) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ExitEnrollmentHandler(
    ICampaignEnrollmentRepository enrollmentRepository)
    : ICommandHandler<ExitEnrollmentCommand>
{
    public async Task<Unit> Handle(ExitEnrollmentCommand command, CancellationToken ct)
    {
        var tenantId     = new TenantId(command.TenantId);
        var enrollmentId = new CampaignEnrollmentId(command.EnrollmentId);

        var enrollment = await enrollmentRepository.FindByIdAsync(enrollmentId, tenantId, ct)
            ?? throw new CampaignEnrollmentNotFoundException(enrollmentId.Value);

        enrollment.Exit(command.Reason);
        await enrollmentRepository.UpdateAsync(enrollment, ct);
        return Unit.Value;
    }
}

// ── RecordCampaignResponseCommand ─────────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record RecordCampaignResponseCommand(
    Guid    TenantId,
    Guid    BusinessUnitId,
    Guid    CampaignId,
    Guid    ContactId,
    string  ResponseType,   // "Interested" | "NotInterested" | "RequestedDemo" | "Unsubscribed"
    string? Notes = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class RecordCampaignResponseHandler(
    ICampaignResponseRepository responseRepository)
    : ICommandHandler<RecordCampaignResponseCommand, Guid>
{
    public async Task<Guid> Handle(RecordCampaignResponseCommand command, CancellationToken ct)
    {
        if (!Enum.TryParse<ResponseType>(command.ResponseType, ignoreCase: true, out var responseType))
            throw new CampaignDomainException($"Unknown ResponseType '{command.ResponseType}'.");

        var tenantId = new TenantId(command.TenantId);

        // NOTE: Application layer is responsible for verifying that the contact belongs
        // to the campaign's segment (cross-context query to CRM) before reaching here.
        // The aggregate only validates its own internal state invariants.

        var response = CampaignResponse.Record(
            tenantId, command.BusinessUnitId,
            command.CampaignId, command.ContactId,
            responseType, command.Notes);

        await responseRepository.AddAsync(response, ct);
        return response.Id.Value;
    }
}
