using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.SalesManagement.Domain.DomainEvents;

public sealed record CustomerCreditHoldPlaced(
    Guid CustomerId,
    Guid TenantId,
    string CustomerNumber,
    string Reason,
    Guid PlacedByUserId,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;

public sealed record CustomerCreditHoldReleased(
    Guid CustomerId,
    Guid TenantId,
    string CustomerNumber,
    Guid ReleasedByUserId,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;

public sealed record CustomerCreditLimitChanged(
    Guid CustomerId,
    Guid TenantId,
    decimal? PreviousLimit,
    decimal? NewLimit,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;

public sealed record CustomerCommercialTermsChanged(
    Guid CustomerId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;
