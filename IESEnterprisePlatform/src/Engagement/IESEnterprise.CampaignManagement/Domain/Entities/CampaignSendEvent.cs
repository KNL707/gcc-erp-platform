using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Entities;

public sealed class CampaignSendEvent
{
    private CampaignSendEvent() { }

    public Guid Id { get; private set; }
    public TenantId TenantId { get; private set; } = null!;
    public Guid SendAttemptId { get; private set; }
    public string ProviderEventId { get; private set; } = null!;
    public string EventType { get; private set; } = null!;
    public DateTimeOffset OccurredAt { get; private set; }
    public string? LinkUrl { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }

    public static CampaignSendEvent Create(
        TenantId tenantId, Guid sendAttemptId, string providerEventId,
        string eventType, DateTimeOffset occurredAt, string? linkUrl) => new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SendAttemptId = sendAttemptId,
            ProviderEventId = providerEventId,
            EventType = eventType,
            OccurredAt = occurredAt,
            LinkUrl = linkUrl,
            ReceivedAt = DateTimeOffset.UtcNow
        };
}