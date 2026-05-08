using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.CampaignManagement.Application.Commands;

// ── CreateCampaignSegmentCommand ──────────────────────────────────────────────

[Permission("Segment:Create")]
public sealed record CreateCampaignSegmentCommand(
    Guid   TenantId,
    Guid   BusinessUnitId,
    string Name,
    string SourceType,          // "DynamicCrm" | "StaticList"
    Guid   ExternalReferenceId,
    string? Description = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateCampaignSegmentHandler(
    ICampaignSegmentRepository segmentRepository)
    : ICommandHandler<CreateCampaignSegmentCommand, Guid>
{
    public async Task<Guid> Handle(CreateCampaignSegmentCommand command, CancellationToken ct)
    {
        if (!Enum.TryParse<SegmentSourceType>(command.SourceType, ignoreCase: true, out var sourceType))
            throw new CampaignDomainException($"Unknown SegmentSourceType '{command.SourceType}'.");

        var tenantId = new TenantId(command.TenantId);
        var source   = new SegmentSource(sourceType, command.ExternalReferenceId);

        var segment = CampaignSegment.Create(
            tenantId, command.BusinessUnitId,
            command.Name, source, command.Description);

        await segmentRepository.AddAsync(segment, ct);
        return segment.Id.Value;
    }
}

// ── ArchiveCampaignSegmentCommand ─────────────────────────────────────────────

[Permission("Segment:Manage")]
public sealed record ArchiveCampaignSegmentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SegmentId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ArchiveCampaignSegmentHandler(
    ICampaignSegmentRepository segmentRepository)
    : ICommandHandler<ArchiveCampaignSegmentCommand>
{
    public async Task<Unit> Handle(ArchiveCampaignSegmentCommand command, CancellationToken ct)
    {
        var tenantId  = new TenantId(command.TenantId);
        var segmentId = new CampaignSegmentId(command.SegmentId);

        var segment = await segmentRepository.FindByIdAsync(segmentId, tenantId, ct)
            ?? throw new CampaignSegmentNotFoundException(segmentId.Value);

        segment.Archive();
        await segmentRepository.UpdateAsync(segment, ct);
        return Unit.Value;
    }
}

// ── CreateSingleSendCampaignCommand ───────────────────────────────────────────

[Permission("Campaign:Create")]
public sealed record CreateSingleSendCampaignCommand(
    Guid    TenantId,
    Guid    BusinessUnitId,
    string  Name,
    Guid    SegmentId,
    Guid    EmailTemplateId,
    string? Description      = null,
    decimal? BudgetAmount    = null,
    string?  BudgetCurrency  = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateSingleSendCampaignHandler(
    ISingleSendCampaignRepository campaignRepository)
    : ICommandHandler<CreateSingleSendCampaignCommand, Guid>
{
    public async Task<Guid> Handle(CreateSingleSendCampaignCommand command, CancellationToken ct)
    {
        var tenantId  = new TenantId(command.TenantId);
        var segmentId = new CampaignSegmentId(command.SegmentId);

        CampaignBudget? budget = null;
        if (command.BudgetAmount.HasValue && !string.IsNullOrWhiteSpace(command.BudgetCurrency))
            budget = new CampaignBudget(command.BudgetAmount.Value, command.BudgetCurrency);

        var campaign = SingleSendCampaign.Create(
            tenantId, command.BusinessUnitId,
            command.Name, segmentId,
            command.EmailTemplateId,
            command.Description, budget);

        await campaignRepository.AddAsync(campaign, ct);
        return campaign.Id.Value;
    }
}

// ── CreateAbTestCampaignCommand ───────────────────────────────────────────────

[Permission("Campaign:Create")]
public sealed record CreateAbTestCampaignCommand(
    Guid    TenantId,
    Guid    BusinessUnitId,
    string  Name,
    Guid    SegmentId,
    Guid    VariantATemplateId,
    int     VariantASplitRatio,
    string  VariantALabel,
    Guid    VariantBTemplateId,
    int     VariantBSplitRatio,
    string  VariantBLabel,
    string? Description     = null,
    decimal? BudgetAmount   = null,
    string?  BudgetCurrency = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateAbTestCampaignHandler(
    ISingleSendCampaignRepository campaignRepository)
    : ICommandHandler<CreateAbTestCampaignCommand, Guid>
{
    public async Task<Guid> Handle(CreateAbTestCampaignCommand command, CancellationToken ct)
    {
        var tenantId  = new TenantId(command.TenantId);
        var segmentId = new CampaignSegmentId(command.SegmentId);

        var variantA  = new EmailVariant(command.VariantATemplateId, command.VariantASplitRatio, command.VariantALabel);
        var variantB  = new EmailVariant(command.VariantBTemplateId, command.VariantBSplitRatio, command.VariantBLabel);

        CampaignBudget? budget = null;
        if (command.BudgetAmount.HasValue && !string.IsNullOrWhiteSpace(command.BudgetCurrency))
            budget = new CampaignBudget(command.BudgetAmount.Value, command.BudgetCurrency);

        var campaign = SingleSendCampaign.CreateAbTest(
            tenantId, command.BusinessUnitId,
            command.Name, segmentId,
            variantA, variantB,
            command.Description, budget);

        await campaignRepository.AddAsync(campaign, ct);
        return campaign.Id.Value;
    }
}

// ── ScheduleSingleSendCampaignCommand ─────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record ScheduleSingleSendCampaignCommand(
    Guid           TenantId,
    Guid           BusinessUnitId,
    Guid           CampaignId,
    DateTimeOffset ScheduledAt) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ScheduleSingleSendCampaignHandler(
    ISingleSendCampaignRepository campaignRepository)
    : ICommandHandler<ScheduleSingleSendCampaignCommand>
{
    public async Task<Unit> Handle(ScheduleSingleSendCampaignCommand command, CancellationToken ct)
    {
        var tenantId   = new TenantId(command.TenantId);
        var campaignId = new SingleSendCampaignId(command.CampaignId);

        var campaign = await campaignRepository.FindByIdAsync(campaignId, tenantId, ct)
            ?? throw new CampaignNotFoundException(campaignId.Value);

        campaign.Schedule(command.ScheduledAt);
        await campaignRepository.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

// ── MarkCampaignSentCommand ───────────────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record MarkCampaignSentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class MarkCampaignSentHandler(
    ISingleSendCampaignRepository campaignRepository)
    : ICommandHandler<MarkCampaignSentCommand>
{
    public async Task<Unit> Handle(MarkCampaignSentCommand command, CancellationToken ct)
    {
        var tenantId   = new TenantId(command.TenantId);
        var campaignId = new SingleSendCampaignId(command.CampaignId);

        var campaign = await campaignRepository.FindByIdAsync(campaignId, tenantId, ct)
            ?? throw new CampaignNotFoundException(campaignId.Value);

        campaign.MarkSent();
        await campaignRepository.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

// ── CompleteSingleSendCampaignCommand ─────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record CompleteSingleSendCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CompleteSingleSendCampaignHandler(
    ISingleSendCampaignRepository campaignRepository)
    : ICommandHandler<CompleteSingleSendCampaignCommand>
{
    public async Task<Unit> Handle(CompleteSingleSendCampaignCommand command, CancellationToken ct)
    {
        var tenantId   = new TenantId(command.TenantId);
        var campaignId = new SingleSendCampaignId(command.CampaignId);

        var campaign = await campaignRepository.FindByIdAsync(campaignId, tenantId, ct)
            ?? throw new CampaignNotFoundException(campaignId.Value);

        campaign.Complete();
        await campaignRepository.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}

// ── SelectWinningVariantCommand ───────────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record SelectWinningVariantCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId,
    Guid WinningEmailTemplateId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class SelectWinningVariantHandler(
    ISingleSendCampaignRepository campaignRepository)
    : ICommandHandler<SelectWinningVariantCommand>
{
    public async Task<Unit> Handle(SelectWinningVariantCommand command, CancellationToken ct)
    {
        var tenantId   = new TenantId(command.TenantId);
        var campaignId = new SingleSendCampaignId(command.CampaignId);

        var campaign = await campaignRepository.FindByIdAsync(campaignId, tenantId, ct)
            ?? throw new CampaignNotFoundException(campaignId.Value);

        campaign.SelectWinningVariant(command.WinningEmailTemplateId);
        await campaignRepository.UpdateAsync(campaign, ct);
        return Unit.Value;
    }
}
