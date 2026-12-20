using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.SalesManagement.Domain.DomainEvents;

/// <summary>
/// SLS-17b — loser Customer was merged into survivor. Consumers re-point Quote/Order CustomerId.
/// </summary>
public sealed record CustomerMerged(
    Guid LoserCustomerId,
    Guid TenantId,
    Guid SurvivorCustomerId,
    string SurvivorLegalName,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;
