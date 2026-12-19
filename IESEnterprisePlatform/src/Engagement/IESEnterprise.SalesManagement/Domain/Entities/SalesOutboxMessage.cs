// Durable outbox row — written in the SAME SaveChangesAsync() as the aggregate
// (Campaign/CRM pattern). MassTransit EF outbox is non-functional with
// tenant-resolved SalesDbContext connections.
//
// Rule 5.12 EF constructor pattern (private parameterless ctor).
// Rule 5.7 — Ids are plain records, no interface.

using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.SalesManagement.Domain.Entities;

public sealed record SalesOutboxMessageId(Guid Value)
{
    public static SalesOutboxMessageId New() => new(Guid.NewGuid());
}

public sealed class SalesOutboxMessage : Entity<SalesOutboxMessageId>
{
    private SalesOutboxMessage() : base(SalesOutboxMessageId.New()) { }

    public Guid TenantId { get; private set; }
    public string EventType { get; private set; } = null!; // assembly-qualified name
    public string PayloadJson { get; private set; } = null!;
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public int AttemptCount { get; private set; }
    public string? LastError { get; private set; }

    public static SalesOutboxMessage Create(
        Guid tenantId, string eventType, string payloadJson, DateTimeOffset occurredAt)
    {
        return new SalesOutboxMessage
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
