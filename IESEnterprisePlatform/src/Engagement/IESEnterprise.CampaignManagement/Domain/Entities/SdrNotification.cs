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
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }

    public static SdrNotification Create(
        Guid tenantId, Guid businessUnitId, Guid contactId, string message)
    {
        return new SdrNotification
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            ContactId = contactId,
            Message = message,
            IsRead = false,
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
