using IESEnterprise.ActivityLog.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.ActivityLog.Domain.DomainEvents;

public sealed record ActivityCreated(
    Guid ActivityId,
    Guid TenantId,
    Guid BusinessUnitId,
    RelatedEntityType RelatedEntityType,
    Guid RelatedEntityId,
    ActivityType Type,
    string Subject,
    Guid AssignedToUserId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record ActivityCompleted(
    Guid ActivityId,
    Guid TenantId,
    Guid CompletedByUserId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record WhatsAppMessageAttributed(
    Guid TenantId,
    Guid BusinessUnitId,
    string RelatedEntityType,
    Guid RelatedEntityId,
    string WhatsAppNumber,
    string MessageBody,
    string ProviderMessageId,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;