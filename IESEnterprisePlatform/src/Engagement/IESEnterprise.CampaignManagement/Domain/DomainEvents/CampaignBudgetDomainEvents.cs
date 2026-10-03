using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CampaignManagement.Domain.DomainEvents;

// ── CAM-BUDGET-1 ──────────────────────────────────────────────────────────────

public sealed record CampaignBudgetSet(
    Guid CampaignId,
    Guid TenantId,
    Guid BusinessUnitId,
    string CampaignKind,          // SingleSend | Workflow
    decimal Amount,
    string Currency,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record CampaignBudgetCleared(
    Guid CampaignId,
    Guid TenantId,
    Guid BusinessUnitId,
    string CampaignKind,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record CampaignSpendItemAdded(
    Guid SpendItemId,
    Guid CampaignId,
    Guid TenantId,
    Guid BusinessUnitId,
    string CampaignKind,
    SpendCategory Category,
    SpendType Type,
    decimal Amount,
    string Currency,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record CampaignSpendItemUpdated(
    Guid SpendItemId,
    Guid CampaignId,
    Guid TenantId,
    SpendCategory Category,
    SpendType Type,
    decimal Amount,
    string Currency,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record CampaignSpendItemDeleted(
    Guid SpendItemId,
    Guid CampaignId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;
