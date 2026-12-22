using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.SalesManagement.Domain.DomainEvents;

public sealed record CustomerTaxProfileChanged(
    Guid CustomerId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;
