using IESEnterprise.ActivityLog.Domain.DomainEvents;
using IESEnterprise.ActivityLog.Domain.Exceptions;
using IESEnterprise.ActivityLog.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.ActivityLog.Domain.Aggregates;

public sealed record ActivityId(Guid Value)
{
    public static ActivityId New() => new(Guid.NewGuid());
}

public sealed class Activity : AggregateRoot<ActivityId>
{
    // EF Core private constructor — always a NEW Guid, never Guid.Empty (rule 5.12)
    private Activity() : base(ActivityId.New()) { }

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public RelatedEntityType RelatedEntityType { get; private set; }
    public Guid RelatedEntityId { get; private set; }
    public ActivityType Type { get; private set; }
    public ActivityStatus Status { get; private set; }
    public string Subject { get; private set; } = null!;
    public string? Description { get; private set; }
    public DateTimeOffset? DueAt { get; private set; }
    public DateTimeOffset? OccurredAt { get; private set; }
    public TimeSpan? Duration { get; private set; }
    public Guid AssignedToUserId { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public bool IsDeleted { get; private set; }

    // WA-3 — WhatsAppMessage only, all nullable (rule 5.24).
    public string? WhatsAppNumber { get; private set; }
    public WhatsAppDirection? Direction { get; private set; }
    public string? ProviderMessageId { get; private set; }
    public WhatsAppMessageStatus? DeliveryStatus { get; private set; }

    // SLS-24 — external calendar/CRM sync metadata (nullable additive, rule 5.24).
    public string? ExternalSyncProvider { get; private set; }
    public string? ExternalSyncId { get; private set; }
    public DateTimeOffset? ExternalSyncedAt { get; private set; }

    public static Activity CreateTask(
        TenantId tenantId, Guid businessUnitId, RelatedEntityType relatedType,
        Guid relatedId, string subject, string? description,
        DateTimeOffset dueAt, Guid assignedToUserId, Guid createdByUserId)
    {
        RequireSubject(subject);

        var activity = new Activity
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            RelatedEntityType = relatedType,
            RelatedEntityId = relatedId,
            Type = ActivityType.Task,
            Status = ActivityStatus.Open,
            Subject = subject,
            Description = description,
            DueAt = dueAt,
            AssignedToUserId = assignedToUserId,
            CreatedByUserId = createdByUserId,
            CreatedAt = DateTimeOffset.UtcNow
        };

        activity.RaiseCreated(ActivityType.Task);
        return activity;
    }

    public static Activity CreateLoggedCall(
        TenantId tenantId, Guid businessUnitId, RelatedEntityType relatedType,
        Guid relatedId, string subject, string? description,
        DateTimeOffset occurredAt, TimeSpan? duration, Guid createdByUserId)
    {
        RequireSubject(subject);

        var activity = new Activity
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            RelatedEntityType = relatedType,
            RelatedEntityId = relatedId,
            Type = ActivityType.Call,
            Status = ActivityStatus.Completed,
            Subject = subject,
            Description = description,
            OccurredAt = occurredAt,
            Duration = duration,
            AssignedToUserId = createdByUserId,
            CreatedByUserId = createdByUserId,
            CreatedAt = DateTimeOffset.UtcNow,
            CompletedAt = occurredAt
        };

        activity.RaiseCreated(ActivityType.Call);
        return activity;
    }

    public static Activity CreateScheduledCall(
        TenantId tenantId, Guid businessUnitId, RelatedEntityType relatedType,
        Guid relatedId, string subject, string? description,
        DateTimeOffset scheduledAt, Guid assignedToUserId, Guid createdByUserId)
    {
        RequireSubject(subject);

        var activity = new Activity
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            RelatedEntityType = relatedType,
            RelatedEntityId = relatedId,
            Type = ActivityType.Call,
            Status = ActivityStatus.Open,
            Subject = subject,
            Description = description,
            OccurredAt = scheduledAt,
            AssignedToUserId = assignedToUserId,
            CreatedByUserId = createdByUserId,
            CreatedAt = DateTimeOffset.UtcNow
        };

        activity.RaiseCreated(ActivityType.Call);
        return activity;
    }

    public static Activity CreateLoggedMeeting(
        TenantId tenantId, Guid businessUnitId, RelatedEntityType relatedType,
        Guid relatedId, string subject, string? description,
        DateTimeOffset occurredAt, TimeSpan? duration, Guid createdByUserId)
    {
        RequireSubject(subject);

        var activity = new Activity
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            RelatedEntityType = relatedType,
            RelatedEntityId = relatedId,
            Type = ActivityType.Meeting,
            Status = ActivityStatus.Completed,
            Subject = subject,
            Description = description,
            OccurredAt = occurredAt,
            Duration = duration,
            AssignedToUserId = createdByUserId,
            CreatedByUserId = createdByUserId,
            CreatedAt = DateTimeOffset.UtcNow,
            CompletedAt = occurredAt
        };

        activity.RaiseCreated(ActivityType.Meeting);
        return activity;
    }

    public static Activity CreateNote(
        TenantId tenantId, Guid businessUnitId, RelatedEntityType relatedType,
        Guid relatedId, string subject, string? description, Guid createdByUserId)
    {
        RequireSubject(subject);

        var activity = new Activity
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            RelatedEntityType = relatedType,
            RelatedEntityId = relatedId,
            Type = ActivityType.Note,
            Status = ActivityStatus.Completed,
            Subject = subject,
            Description = description,
            AssignedToUserId = createdByUserId,
            CreatedByUserId = createdByUserId,
            CreatedAt = DateTimeOffset.UtcNow,
            CompletedAt = DateTimeOffset.UtcNow
        };

        activity.RaiseCreated(ActivityType.Note);
        return activity;
    }

    public static Activity CreateWhatsAppMessage(
        TenantId tenantId, Guid businessUnitId, RelatedEntityType relatedType,
        Guid relatedId, WhatsAppDirection direction, string whatsAppNumber,
        string body, string? providerMessageId, Guid createdByUserId)
    {
        if (string.IsNullOrWhiteSpace(whatsAppNumber))
            throw new ActivityDomainException("WhatsApp number is required.");
        if (string.IsNullOrWhiteSpace(body))
            throw new ActivityDomainException("Message body is required.");

        var trimmedNumber = whatsAppNumber.Trim();
        var subject = direction == WhatsAppDirection.Inbound
            ? $"WhatsApp from {trimmedNumber}"
            : $"WhatsApp to {trimmedNumber}";

        var activity = new Activity
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            RelatedEntityType = relatedType,
            RelatedEntityId = relatedId,
            Type = ActivityType.WhatsAppMessage,
            Status = ActivityStatus.Completed,
            Subject = subject,
            Description = body,
            AssignedToUserId = createdByUserId,
            CreatedByUserId = createdByUserId,
            CreatedAt = DateTimeOffset.UtcNow,
            CompletedAt = DateTimeOffset.UtcNow,
            WhatsAppNumber = trimmedNumber,
            Direction = direction,
            ProviderMessageId = providerMessageId,
            DeliveryStatus = direction == WhatsAppDirection.Outbound
                ? WhatsAppMessageStatus.Sent
                : null
        };

        activity.RaiseCreated(ActivityType.WhatsAppMessage);
        return activity;
    }

    public void UpdateWhatsAppDeliveryStatus(WhatsAppMessageStatus newStatus)
    {
        if (Type != ActivityType.WhatsAppMessage)
            throw new ActivityDomainException($"Activity '{Id}' is not a WhatsAppMessage — cannot set delivery status.");
        if (Direction != WhatsAppDirection.Outbound)
            throw new ActivityDomainException($"Activity '{Id}' is Inbound — delivery status does not apply.");

        DeliveryStatus = newStatus;
    }

    /// <summary>SLS-24 — records external-system sync linkage (metadata only).</summary>
    public void SetExternalSyncMetadata(string? provider, string? externalId, DateTimeOffset? syncedAt = null)
    {
        if (string.IsNullOrWhiteSpace(provider) && string.IsNullOrWhiteSpace(externalId))
        {
            ExternalSyncProvider = null;
            ExternalSyncId = null;
            ExternalSyncedAt = null;
            return;
        }

        if (string.IsNullOrWhiteSpace(provider))
            throw new ActivityDomainException("External sync provider is required when an external id is set.");
        if (string.IsNullOrWhiteSpace(externalId))
            throw new ActivityDomainException("External sync id is required when a provider is set.");

        ExternalSyncProvider = provider.Trim();
        if (ExternalSyncProvider.Length > 50)
            throw new ActivityDomainException("External sync provider cannot exceed 50 characters.");

        ExternalSyncId = externalId.Trim();
        if (ExternalSyncId.Length > 200)
            throw new ActivityDomainException("External sync id cannot exceed 200 characters.");

        ExternalSyncedAt = syncedAt ?? DateTimeOffset.UtcNow;
    }

    public void Complete(Guid completedByUserId)
    {
        if (Type is not (ActivityType.Task or ActivityType.Call or ActivityType.Meeting))
            throw new ActivityDomainException($"Activities of type '{Type}' cannot be completed.");
        if (Status == ActivityStatus.Completed)
            throw new ActivityDomainException($"Activity '{Id}' is already completed.");

        Status = ActivityStatus.Completed;
        CompletedAt = DateTimeOffset.UtcNow;
        RaiseDomainEvent(new ActivityCompleted(Id.Value, TenantId.Value, completedByUserId, DateTimeOffset.UtcNow));
    }

    public void Cancel()
    {
        if (Type is not (ActivityType.Task or ActivityType.Call or ActivityType.Meeting))
            throw new ActivityDomainException($"Activities of type '{Type}' cannot be cancelled.");
        if (Status != ActivityStatus.Open)
            throw new ActivityDomainException($"Only an Open activity can be cancelled — '{Id}' is '{Status}'.");

        Status = ActivityStatus.Cancelled;
    }

    public void Reschedule(DateTimeOffset newDueAt)
    {
        if (Type != ActivityType.Task)
            throw new ActivityDomainException("Only Tasks can be rescheduled.");
        if (Status == ActivityStatus.Completed)
            throw new ActivityDomainException($"Cannot reschedule a completed activity '{Id}'.");

        DueAt = newDueAt;
    }

    public void SoftDelete()
    {
        if (IsDeleted)
            throw new ActivityDomainException($"Activity '{Id}' is already deleted.");
        IsDeleted = true;
    }

    private void RaiseCreated(ActivityType type) =>
        RaiseDomainEvent(new ActivityCreated(
            Id.Value, TenantId.Value, BusinessUnitId, RelatedEntityType, RelatedEntityId,
            type, Subject, AssignedToUserId, DateTimeOffset.UtcNow));

    private static void RequireSubject(string subject)
    {
        if (string.IsNullOrWhiteSpace(subject))
            throw new ActivityDomainException("Subject is required.");
    }
}
