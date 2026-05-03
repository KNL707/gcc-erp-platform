using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CustomerRelationship.Domain.DomainEvents;

public sealed record AccountCreated(
    Guid AccountId,
    Guid TenantId,
    string Name,
    string AccountType,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record AccountUpdated(
    Guid AccountId,
    Guid TenantId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ContactCreated(
    Guid ContactId,
    Guid AccountId,
    Guid TenantId,
    string FullName,
    string Email,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record LeadCreated(
    Guid LeadId,
    Guid TenantId,
    Guid? AccountId,
    string Description,
    string Source,
    DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>
/// Published when a Lead is qualified and ready to become an Opportunity.
/// Consumed by SalesManagement context to create an Opportunity.
/// Cross-context boundary — published via MassTransit Outbox.
/// </summary>
public sealed record LeadQualified(
    Guid LeadId,
    Guid TenantId,
    Guid AccountId,
    Guid? ContactId,
    string Description,
    string Source,
    Guid QualifiedByUserId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record LeadDisqualified(
    Guid LeadId,
    Guid TenantId,
    string Reason,
    DateTimeOffset OccurredAt) : IDomainEvent;
