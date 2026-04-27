using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.Platform.SharedKernel.Domain.Primitives;

/// <summary>
/// Wraps a domain event for cross-context delivery via MassTransit and the Outbox.
/// Every message that crosses a bounded context boundary must use this envelope.
///
/// The envelope carries:
/// - MessageId: idempotency key — consuming handlers check this before processing
/// - TenantSlug: used by Silo-mode consumers to resolve the correct DB connection
///   (background consumers have no HTTP context, so they cannot use ITenantContext)
/// - ContextSource: identifies the originating bounded context for observability
/// - Payload: the actual domain event
/// - OccurredAt: the precise UTC timestamp from the originating aggregate
/// </summary>
/// <typeparam name="TEvent">The domain event type being transported.</typeparam>
public sealed record DomainEventEnvelope<TEvent>
    where TEvent : IDomainEvent
{
    /// <summary>
    /// Unique message identifier. Consuming handlers must check this against
    /// their ProcessedMessageId store before processing to ensure idempotency.
    /// </summary>
    public Guid MessageId { get; init; }

    /// <summary>
    /// The URL-safe tenant slug (e.g. "acme", "beta-group").
    /// Background consumers use this to resolve the Silo database connection
    /// via ITenantConnectionResolver. Never use ITenantContext in consumers.
    /// </summary>
    public string TenantSlug { get; init; } = string.Empty;

    /// <summary>
    /// The short name of the bounded context that published this event
    /// (e.g. "SalesManagement", "CampaignManagement").
    /// Used for observability, tracing, and debugging.
    /// </summary>
    public string ContextSource { get; init; } = string.Empty;

    /// <summary>The domain event payload.</summary>
    public TEvent Payload { get; init; } = default!;

    /// <summary>The UTC instant at which the originating domain event occurred.</summary>
    public DateTimeOffset OccurredAt { get; init; }

    /// <summary>
    /// Creates a new envelope for cross-context publishing.
    /// Called by the EventPublisher in the Infrastructure layer — not by domain code.
    /// </summary>
    public static DomainEventEnvelope<TEvent> Create(
        string tenantSlug,
        string contextSource,
        TEvent payload) => new()
        {
            MessageId    = Guid.NewGuid(),
            TenantSlug   = tenantSlug,
            ContextSource = contextSource,
            Payload      = payload,
            OccurredAt   = payload.OccurredAt,
        };
}
