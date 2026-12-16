using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.SalesManagement.Domain.DomainEvents;

public sealed record SalesOrderConfirmed(
    Guid SalesOrderId,
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SourceQuoteId,
    decimal GrandTotal,
    string CurrencyCode,
    Guid? SalesRepUserId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record SalesOrderCancelled(
    Guid SalesOrderId,
    Guid TenantId,
    Guid BusinessUnitId,
    decimal GrandTotal,
    string Reason,
    DateTimeOffset OccurredAt) : IDomainEvent;
