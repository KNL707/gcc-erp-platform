using IESEnterprise.Platform.SharedKernel;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.DomainEvents;

public sealed record SalesMethodCreated(SalesMethodId MethodId, string Name) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record SalesMethodDeactivated(SalesMethodId MethodId) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record SalesTerritoryCreated(SalesTerritoryId TerritoryId, string Name, Guid BusinessUnitId, TenantId TenantId) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record SalesTerritoryDeactivated(SalesTerritoryId TerritoryId) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record RepresentativeAssigned(SalesTerritoryId TerritoryId, SalesRepresentativeId RepId, Guid UserId) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record QuoteCreated(QuoteId QuoteId, Guid OpportunityId, Guid BusinessUnitId, TenantId TenantId) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record QuoteIssued(QuoteId QuoteId, Guid OpportunityId, decimal TotalAmount) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record QuoteAccepted(QuoteId QuoteId, Guid OpportunityId, decimal TotalAmount) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record QuoteRejected(QuoteId QuoteId, Guid OpportunityId, string Reason) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}

public sealed record PriceListCreated(PriceListId PriceListId, string Name, Guid BusinessUnitId, TenantId TenantId) : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
}