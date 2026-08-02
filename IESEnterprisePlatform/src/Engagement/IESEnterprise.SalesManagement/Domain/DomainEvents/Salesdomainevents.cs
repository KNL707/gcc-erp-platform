using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.SalesManagement.Domain.DomainEvents;

// Rules (ArchUnit enforced):
//   - sealed records only
//   - OccurredAt must be present
//   - Primitive types only (Guid, string, decimal, DateTimeOffset) — no domain VOs

public sealed record SalesMethodCreated(
    Guid MethodId,
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record SalesMethodDeactivated(
    Guid MethodId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record SalesTerritoryCreated(
    Guid TerritoryId,
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string TerritoryType,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record SalesTerritoryDeactivated(
    Guid TerritoryId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record RepresentativeAssigned(
    Guid TerritoryId,
    Guid TenantId,
    Guid RepresentativeId,
    Guid UserId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record QuoteCreated(
    Guid QuoteId,
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId,
    string QuoteNumber,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record QuoteIssued(
    Guid QuoteId,
    Guid TenantId,
    Guid OpportunityId,
    decimal TotalAmount,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record QuoteAccepted(
    Guid QuoteId,
    Guid TenantId,
    Guid OpportunityId,
    decimal TotalAmount,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record QuoteRejected(
    Guid QuoteId,
    Guid TenantId,
    Guid OpportunityId,
    string Reason,
    DateTimeOffset OccurredAt) : IDomainEvent;


public sealed record PriceBookCreated(
    Guid PriceBookId,
    Guid TenantId,
    Guid? BusinessUnitId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record PriceRuleCreated(
    Guid PriceRuleId,
    Guid TenantId,
    Guid? BusinessUnitId,
    string Name,
    decimal DiscountPercent,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record PriceRuleDeactivated(
    Guid PriceRuleId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record DiscountScheduleCreated(
    Guid DiscountScheduleId,
    Guid TenantId,
    Guid? BusinessUnitId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record DiscountScheduleDeactivated(
    Guid DiscountScheduleId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record PriceListCreated(
    Guid PriceListId,
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

