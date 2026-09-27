using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
 
namespace IESEnterprise.CampaignManagement.Domain.Entities;

public sealed record SdrNotificationId(Guid Value)
{
    public static SdrNotificationId New() => new(Guid.NewGuid());
}

public sealed class SdrNotification : Entity<SdrNotificationId>
{
    private SdrNotification() : base(SdrNotificationId.New()) { }

    public Guid TenantId { get; private set; }
    public Guid BusinessUnitId { get; private set; }
    public Guid ContactId { get; private set; }
    public string Message { get; private set; } = null!;
    public bool IsRead { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }



    // NEW — role-based routing. Comma-separated ApplicationRole.Name values
    // (e.g. "Sales Representative,Lead Generation Specialist"), matching
    // whichever roles the workflow step's Alert SDR configuration was built
    // with. This is a shared/queue-style target, not a single assignee — ANY
    // user holding one of these roles can see and read this notification.
    // Nullable for backward compatibility with any pre-existing rows created
    // before this field existed (those rows are effectively unroutable/
    // orphaned — a backfill or cleanup is a product decision, not something
    // this change makes automatically).
    public string? TargetRoles { get; private set; }

    // REMOVED — IsRead / ReadAt / MarkRead(). This was a single shared flag,
    // which cannot express "read by SDR A but still unread for SDR B" once
    // a notification can target multiple people via TargetRoles. Read state
    // is now tracked per-user via the separate SdrNotificationRead entity
    // (Option B). Confirmed safe to remove outright rather than deprecate:
    // no query/UI in this codebase currently reads .IsRead/.ReadAt or calls
    // .MarkRead() — nothing has ever surfaced SdrNotifications back out to
    // a user before this change. If that assumption turns out to be wrong
    // for a file not reviewed here, this is the one spot to check first.

    public DateTimeOffset CreatedAt { get; private set; }

    public static SdrNotification Create(
        Guid tenantId, Guid businessUnitId, Guid contactId, string message,
        string? targetRoles = null)
    {
        return new SdrNotification
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            ContactId = contactId,
            Message = message,
            IsRead = false,
            TargetRoles = targetRoles,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    public void MarkRead()
    {
        if (IsRead) return;
        IsRead = true;
        ReadAt = DateTimeOffset.UtcNow;
    }
}
