using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CampaignManagement.Domain.Entities;

public sealed record CampaignOutboxMessageId(Guid Value)
{
    public static CampaignOutboxMessageId New() => new(Guid.NewGuid());
}

public sealed class CampaignOutboxMessage : Entity<CampaignOutboxMessageId>
{
    private CampaignOutboxMessage() : base(CampaignOutboxMessageId.New()) { }

    public Guid TenantId { get; private set; }
    public string EventType { get; private set; } = null!;
    public string PayloadJson { get; private set; } = null!;
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public int AttemptCount { get; private set; }
    public string? LastError { get; private set; }

    /// <summary>Serialized WriteProvenance when staged under AI/system attribution.</summary>
    public string? ProvenanceJson { get; private set; }

    public static CampaignOutboxMessage Create(
        Guid tenantId, string eventType, string payloadJson, DateTimeOffset occurredAt,
        string? provenanceJson = null)
        => new()
        {
            TenantId = tenantId,
            EventType = eventType,
            PayloadJson = payloadJson,
            OccurredAt = occurredAt,
            ProvenanceJson = string.IsNullOrWhiteSpace(provenanceJson) ? null : provenanceJson
        };

    public void MarkProcessed(DateTimeOffset processedAt) => ProcessedAt = processedAt;

    public void RecordFailedAttempt(string error)
    {
        AttemptCount++;
        LastError = error.Length > 2000 ? error[..2000] : error;
    }
}
