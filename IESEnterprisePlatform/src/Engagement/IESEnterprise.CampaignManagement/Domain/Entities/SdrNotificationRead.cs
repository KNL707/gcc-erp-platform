using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CampaignManagement.Domain.Entities;

public sealed record SdrNotificationReadId(Guid Value)
{
    public static SdrNotificationReadId New() => new(Guid.NewGuid());
}

// A row exists here if and only if a given user has read a given
// notification. Deliberately NOT pre-populated for every user eligible by
// role at notification-creation time — role membership is dynamic (someone
// can gain/lose the SDR role after the alert already exists), so "eligible
// to see it" is always computed live against current role membership,
// while "has read it" is the only thing that needs a persisted row, and
// only once it actually happens. Unique on (SdrNotificationId, UserId) —
// enforced at the DB level in the EF configuration, not just app logic.
public sealed class SdrNotificationRead : Entity<SdrNotificationReadId>
{
    private SdrNotificationRead() : base(SdrNotificationReadId.New()) { }

    public Guid TenantId { get; private set; }
    public SdrNotificationId SdrNotificationId { get; private set; } = null!;
    public Guid UserId { get; private set; }
    public DateTimeOffset ReadAt { get; private set; }

    public static SdrNotificationRead Create(
        Guid tenantId, SdrNotificationId sdrNotificationId, Guid userId)
    {
        return new SdrNotificationRead
        {
            TenantId = tenantId,
            SdrNotificationId = sdrNotificationId,
            UserId = userId,
            ReadAt = DateTimeOffset.UtcNow
        };
    }
}