using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CustomerRelationship.Domain.DomainEvents;

public sealed record AccountCreated(
    Guid AccountId,
    Guid TenantId,
    string Name,
    string AccountType,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;

public sealed record AccountUpdated(
    Guid AccountId,
    Guid TenantId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;

public sealed record ContactCreated(
    Guid ContactId,
    Guid TenantId,
    Guid AccountId,
    string FullName,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;

public sealed record ContactUpdated(
    Guid ContactId,
    Guid TenantId,
    Guid AccountId,
    string FullName,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;
