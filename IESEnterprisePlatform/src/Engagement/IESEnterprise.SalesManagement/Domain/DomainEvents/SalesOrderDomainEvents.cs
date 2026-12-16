using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.SalesManagement.Domain.DomainEvents;

/// <summary>Raised after Confirm(); commission consumer creates CommissionRecord.</summary>
public sealed record SalesOrderConfirmed(
    Guid SalesOrderId,
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SourceQuoteId,
    decimal GrandTotal,
    string CurrencyCode,
    Guid? SalesRepUserId,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;

/// <summary>Raised when a Confirmed order is cancelled; consumer appends clawbacks.</summary>
public sealed record SalesOrderCancelled(
    Guid SalesOrderId,
    Guid TenantId,
    Guid BusinessUnitId,
    decimal GrandTotal,
    string Reason,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;
