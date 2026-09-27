using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.ActivityLog.Domain.ValueObjects;   // for RelatedEntityType if needed

namespace IESEnterprise.ActivityLog.Domain.Aggregates;

public sealed record WhatsAppUnmatchedMessageId(Guid Value)
{
    public static WhatsAppUnmatchedMessageId New() => new(Guid.NewGuid());
}

public sealed class WhatsAppUnmatchedMessage : AggregateRoot<WhatsAppUnmatchedMessageId>
{
    private WhatsAppUnmatchedMessage() : base(WhatsAppUnmatchedMessageId.New()) { }

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string FromNumber { get; private set; } = null!;
    public string MessageBody { get; private set; } = null!;
    public string Reason { get; private set; } = null!;
    public int CandidateCount { get; private set; }
    public string ProviderMessageId { get; private set; } = null!;
    public DateTimeOffset ReceivedAt { get; private set; }

    public bool IsResolved { get; private set; }
    public bool IsDismissed { get; private set; }

    // Populated only when Resolve(...) is called
    public string? ResolvedRelatedEntityType { get; private set; }
    public Guid? ResolvedRelatedEntityId { get; private set; }
    public Guid? ResolvedBusinessUnitId { get; private set; }
    public Guid? ResolvedByUserId { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }

    public static WhatsAppUnmatchedMessage Create(
        TenantId tenantId,
        Guid businessUnitId,
        string fromNumber,
        string messageBody,
        string reason,
        int candidateCount,
        string providerMessageId)
        => new()
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            FromNumber = fromNumber,
            MessageBody = messageBody,
            Reason = reason,
            CandidateCount = candidateCount,
            ProviderMessageId = providerMessageId,
            ReceivedAt = DateTimeOffset.UtcNow
        };

    /// <summary>
    /// Links the unmatched message to a CRM entity and marks it resolved.
    /// </summary>
    public void Resolve(
        string relatedEntityType,
        Guid relatedEntityId,
        Guid businessUnitId,
        Guid resolvedByUserId)
    {
        if (IsResolved || IsDismissed)
            throw new InvalidOperationException("Message is already resolved or dismissed.");

        ResolvedRelatedEntityType = relatedEntityType;
        ResolvedRelatedEntityId = relatedEntityId;
        ResolvedBusinessUnitId = businessUnitId;
        ResolvedByUserId = resolvedByUserId;
        ResolvedAt = DateTimeOffset.UtcNow;
        IsResolved = true;
    }

    /// <summary>
    /// Marks the message as dismissed (no CRM link).
    /// </summary>
    public void Dismiss(Guid dismissedByUserId)
    {
        if (IsResolved || IsDismissed)
            throw new InvalidOperationException("Message is already resolved or dismissed.");

        ResolvedByUserId = dismissedByUserId;   // who dismissed it
        ResolvedAt = DateTimeOffset.UtcNow;
        IsDismissed = true;
    }
}