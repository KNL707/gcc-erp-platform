namespace IESEnterprise.Platform.SharedKernel.Domain.Primitives;

/// <summary>
/// Base class for all aggregate roots in the IES Enterprise Platform.
/// An aggregate root is the sole entry point for all state changes
/// within its consistency boundary.
///
/// Rules (all ArchUnit enforced):
/// - No public setters on any property
/// - All invariants enforced inside the aggregate — never in application services
/// - State transitions only via explicit domain methods
/// - Domain events raised via RaiseDomainEvent() — never published directly
/// - Aggregates are persisted and loaded only via their IRepository port
/// </summary>
/// <typeparam name="TId">The strongly-typed identifier for this aggregate root.</typeparam>
public abstract class AggregateRoot<TId> : Entity<TId>
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    /// <summary>
    /// The domain events raised by this aggregate during the current operation.
    /// Cleared by the Unit of Work after the outbox message is written.
    /// </summary>
    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    /// <summary>
    /// Initialises the aggregate root with its identity.
    /// </summary>
    /// <param name="id">The unique identifier. Must not be null.</param>
    protected AggregateRoot(TId id) : base(id) { }

    /// <summary>
    /// Registers a domain event to be dispatched after the aggregate
    /// is successfully persisted. Call this from domain methods only —
    /// never from application services or infrastructure.
    /// </summary>
    /// <param name="domainEvent">The domain event to raise.</param>
    protected void RaiseDomainEvent(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent, nameof(domainEvent));
        _domainEvents.Add(domainEvent);
    }

    /// <summary>
    /// Clears all pending domain events. Called by the Unit of Work
    /// infrastructure after events have been written to the outbox.
    /// Must not be called from domain or application code.
    /// </summary>
    public void ClearDomainEvents() => _domainEvents.Clear();
}
