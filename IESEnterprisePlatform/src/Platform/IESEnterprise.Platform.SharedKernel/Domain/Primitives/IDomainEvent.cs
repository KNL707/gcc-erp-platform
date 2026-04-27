namespace IESEnterprise.Platform.SharedKernel.Domain.Primitives;

/// <summary>
/// Marker interface for all domain events in the IES Enterprise Platform.
/// Domain events are immutable records representing something that happened
/// in the domain — always named in the past tense.
///
/// Rules:
/// - All implementations must be sealed records (enforced by ArchUnit CI rule)
/// - Must carry OccurredAt as a precise UTC timestamp
/// - Cross-context events are wrapped in DomainEventEnvelope{T} by the outbox publisher
/// - Must never reference infrastructure types (EF, HTTP, MassTransit)
/// </summary>
public interface IDomainEvent
{
    /// <summary>The UTC instant at which this domain event occurred.</summary>
    DateTimeOffset OccurredAt { get; }
}
