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
    public DateTimeOffset? DueAt { get; private set; }       // Task only
    public DateTimeOffset? OccurredAt { get; private set; }   // Call/Meeting — when it happened / is scheduled
    public TimeSpan? Duration { get; private set; }           // Call/Meeting only
    public Guid AssignedToUserId { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public bool IsDeleted { get; private set; }               // soft delete — matches
                                                              // OpportunityStageAttachment precedent (rule 5.27)

    // WA-3 (Productivity Gap Closure Plan, Track 5) — WhatsAppMessage only,
    // all nullable, no existing caller/row affected (rule 5.24).
    public string? WhatsAppNumber { get; private set; }
    public WhatsAppDirection? Direction { get; private set; }
    public string? ProviderMessageId { get; private set; }     // Meta's "wamid.xxx" — correlates with webhook callbacks
    public WhatsAppMessageStatus? DeliveryStatus { get; private set; }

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

    /// <summary>
    /// Logs a call that has ALREADY HAPPENED. Status starts Completed.
    /// For a call that hasn't happened yet, use CreateScheduledCall.
    /// </summary>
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

    /// <summary>
    /// Schedules a FUTURE call. Status starts Open; OccurredAt holds the
    /// scheduled time until Complete() is called, at which point CompletedAt
    /// is set to the actual completion time (which may differ from the
    /// originally scheduled OccurredAt).
    /// </summary>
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

    /// <summary>Mirrors CreateLoggedCall — same shape, Type = Meeting.</summary>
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

    /// <summary>
    /// Mirrors CreateTask minus DueAt/AssignedToUserId — a Note has no
    /// owner beyond its author. Status defaults to Completed since a Note
    /// is never "open" (flagged design decision — see ACT-1 session note;
    /// confirm before treating as final).
    /// </summary>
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

    /// <summary>
    /// Logs an inbound or outbound WhatsApp message as an Activity (WA-3).
    /// Status is always Completed at creation — a message-log entry has
    /// nothing to "complete", mirroring CreateNote's precedent rather than
    /// inventing new Status semantics for this type (same ACT-1 decision,
    /// applied consistently here rather than re-litigated).
    ///
    /// DeliveryStatus starts at Sent for Outbound (a successful
    /// IWhatsAppProvider.SendMessageAsync call is the only way this factory
    /// gets called for an outbound message) and stays null for Inbound —
    /// "delivery status" has no meaning for a message we received.
    /// </summary>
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

    /// <summary>
    /// Applies a delivery-status update from a webhook callback (WA-3).
    /// No domain event — informational field update, same pattern as
    /// Reschedule()/Opportunity.UpdateValue(). Only valid for Outbound
    /// messages — an Inbound message never has a delivery status to update.
    /// </summary>
    public void UpdateWhatsAppDeliveryStatus(WhatsAppMessageStatus newStatus)
    {
        if (Type != ActivityType.WhatsAppMessage)
            throw new ActivityDomainException($"Activity '{Id}' is not a WhatsAppMessage — cannot set delivery status.");
        if (Direction != WhatsAppDirection.Outbound)
            throw new ActivityDomainException($"Activity '{Id}' is Inbound — delivery status does not apply.");

        DeliveryStatus = newStatus;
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
        // No domain event — informational state change, same rationale as Reschedule below.
    }

    public void Reschedule(DateTimeOffset newDueAt)
    {
        if (Type != ActivityType.Task)
            throw new ActivityDomainException("Only Tasks can be rescheduled.");
        if (Status == ActivityStatus.Completed)
            throw new ActivityDomainException($"Cannot reschedule a completed activity '{Id}'.");

        DueAt = newDueAt;
        // No domain event — informational field update, same pattern as
        // Opportunity.UpdateValue() (rule 5.24-adjacent).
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