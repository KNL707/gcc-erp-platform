using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CustomerRelationship.Domain.Entities;

public sealed record CrmOutboxMessageId(Guid Value)
{
    public static CrmOutboxMessageId New() => new(Guid.NewGuid());
}

public sealed class CrmOutboxMessage : Entity<CrmOutboxMessageId>
{
    private CrmOutboxMessage() : base(CrmOutboxMessageId.New()) { }

    public Guid TenantId { get; private set; }
    public string EventType { get; private set; } = null!;
    public string PayloadJson { get; private set; } = null!;
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public int AttemptCount { get; private set; }
    public string? LastError { get; private set; }

    /// <summary>
    /// Optional serialized <c>WriteProvenance</c> captured when the domain event was staged
    /// (Sprint 2 causal chain). Nullable — pre-provenance rows and non-AI writes leave this null.
    /// </summary>
    public string? ProvenanceJson { get; private set; }

    public static CrmOutboxMessage Create(
        Guid tenantId,
        string eventType,
        string payloadJson,
        DateTimeOffset occurredAt,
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
