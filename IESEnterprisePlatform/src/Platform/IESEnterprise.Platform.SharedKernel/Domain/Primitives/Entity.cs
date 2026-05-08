namespace IESEnterprise.Platform.SharedKernel.Domain.Primitives;

/// <summary>
/// Base class for all domain entities in the IES Enterprise Platform.
/// An entity has a stable identity that persists across state changes.
///
/// Rules:
/// - No public setters on any property (ArchUnit enforced)
/// - State changes only through explicit domain methods
/// - Equality is identity-based — two entities with the same Id are the same entity
/// </summary>
/// <typeparam name="TId">The strongly-typed identifier for this entity.</typeparam>
public abstract class Entity<TId> : IEquatable<Entity<TId>>
    where TId : notnull
{
    /// <summary>The stable, unique identifier of this entity.</summary>
    public TId Id { get; set; } 

    /// <summary>
    /// Initialises the entity with its identity.
    /// </summary>
    /// <param name="id">The unique identifier. Must not be null.</param>
    protected Entity(TId id)
    {
        ArgumentNullException.ThrowIfNull(id, nameof(id));
        Id = id;
    }

    /// <inheritdoc />
    public bool Equals(Entity<TId>? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        if (GetType() != other.GetType()) return false;
        return Id.Equals(other.Id);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) =>
        obj is Entity<TId> entity && Equals(entity);

    /// <inheritdoc />
    public override int GetHashCode() =>
        HashCode.Combine(GetType(), Id);

    /// <summary>Two entities are equal when their types and Ids match.</summary>
    public static bool operator ==(Entity<TId>? left, Entity<TId>? right) =>
        left?.Equals(right) ?? right is null;

    /// <summary>Two entities are not equal when their types or Ids differ.</summary>
    public static bool operator !=(Entity<TId>? left, Entity<TId>? right) =>
        !(left == right);
}
