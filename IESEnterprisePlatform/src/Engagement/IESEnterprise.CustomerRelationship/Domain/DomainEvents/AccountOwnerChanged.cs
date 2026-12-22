using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CustomerRelationship.Domain.DomainEvents;

/// <summary>
/// CM-2 — owner changed. Sales Customer may project read-only account manager.
/// Cross-context when a Sales consumer is wired; mark ITenantScopedMessage then.
/// </summary>
public sealed record AccountOwnerChanged(
    Guid AccountId,
    Guid TenantId,
    Guid? PreviousOwnerUserId,
    Guid? NewOwnerUserId,
    DateTimeOffset OccurredAt) : IDomainEvent;
