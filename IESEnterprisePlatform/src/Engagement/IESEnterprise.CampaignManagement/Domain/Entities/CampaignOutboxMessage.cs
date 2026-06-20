// A real, persisted outbox row — written in the SAME SaveChangesAsync() call
// as the aggregate it originates from, making it atomic with the entity save.
// This is what makes the previous "crash between SaveChanges and IBus.Publish
// loses the message" problem actually go away: the message is durable in SQL
// before the HTTP response even returns. A background worker delivers it
// later, with retries, and the delivery step becomes idempotent and replayable.
//
// Rule 5.12 EF constructor pattern observed (private parameterless ctor).
// Rule 5.7 — Ids are plain records, no interface.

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
    public string EventType { get; private set; } = null!; // assembly-qualified short name
    public string PayloadJson { get; private set; } = null!;
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public int AttemptCount { get; private set; }
    public string? LastError { get; private set; }

    public static CampaignOutboxMessage Create(
        Guid tenantId, string eventType, string payloadJson, DateTimeOffset occurredAt)
    {
        return new CampaignOutboxMessage
        {
            TenantId = tenantId,
            EventType = eventType,
            PayloadJson = payloadJson,
            OccurredAt = occurredAt
        };
    }

    public void MarkProcessed(DateTimeOffset processedAt)
    {
        ProcessedAt = processedAt;
    }

    public void RecordFailedAttempt(string error)
    {
        AttemptCount++;
        LastError = error.Length > 2000 ? error[..2000] : error;
    }
}