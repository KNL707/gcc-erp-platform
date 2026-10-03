using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CampaignManagement.Application.Commands;

// ── CAM-BUDGET-2 — planned budget ─────────────────────────────────────────────

/// <summary>CampaignKind must be "SingleSend" or "Workflow".</summary>
[Permission("Campaign:Manage")]
public sealed record SetCampaignBudgetCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId,
    string CampaignKind,
    decimal Amount,
    string Currency)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record ClearCampaignBudgetCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId,
    string CampaignKind)
    : ICommand, IBusinessUnitScoped;

// ── CAM-BUDGET-2 — spend lines ────────────────────────────────────────────────

[Permission("Campaign:Manage")]
public sealed record AddCampaignSpendItemCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId,
    string CampaignKind,
    string Category,          // SpendCategory name
    string Type,              // SpendType name: Planned | Committed | Actual
    decimal Amount,
    string Currency,
    string Description,
    string? ExternalReference = null,
    DateTimeOffset? IncurredAt = null,
    Guid? CreatedByUserId = null)
    : ICommand<Guid>, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record UpdateCampaignSpendItemCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SpendItemId,
    string Category,
    string Type,
    decimal Amount,
    string Currency,
    string Description,
    string? ExternalReference = null,
    DateTimeOffset? IncurredAt = null)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record DeleteCampaignSpendItemCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SpendItemId)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record ConvertCommittedSpendToActualCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SpendItemId,
    DateTimeOffset? IncurredAt = null)
    : ICommand, IBusinessUnitScoped;

// ── CAM-BUDGET-2 — queries ────────────────────────────────────────────────────

[Permission("Campaign:Read")]
public sealed record GetCampaignBudgetSummaryQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId,
    string CampaignKind)
    : IQuery<CampaignBudgetSummaryDto?>, IBusinessUnitScoped;

[Permission("Campaign:Read")]
public sealed record ListCampaignSpendItemsQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId)
    : IQuery<IReadOnlyList<CampaignSpendItemDto>>, IBusinessUnitScoped;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public sealed record CampaignBudgetSummaryDto(
    Guid CampaignId,
    string CampaignKind,
    string CampaignName,
    decimal? PlannedAmount,
    string? Currency,
    decimal CommittedAmount,
    decimal ActualAmount,
    decimal RemainingAmount,
    decimal UtilizationPct,
    bool SoftLimitExceeded,
    bool HardLimitExceeded,
    bool HasPlannedBudget);

public sealed record CampaignSpendItemDto(
    Guid Id,
    Guid CampaignId,
    string CampaignKind,
    string Category,
    string Type,
    decimal Amount,
    string Currency,
    string Description,
    string? ExternalReference,
    DateTimeOffset? IncurredAt,
    DateTimeOffset CreatedAt);
