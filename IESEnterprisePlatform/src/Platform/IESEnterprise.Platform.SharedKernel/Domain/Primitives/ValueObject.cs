namespace IESEnterprise.Platform.SharedKernel.Domain.Primitives;

/// <summary>
/// Base class for value objects in the IES Enterprise Platform.
/// A value object has no identity — two value objects with identical
/// component values are considered equal.
///
/// Rules (all ArchUnit enforced):
/// - All implementations must be sealed records, not classes
///   (records provide structural equality automatically)
/// - All properties must be init-only or computed — never mutable
/// - Validation is enforced in the constructor — an invalid VO cannot be created
/// - Value objects must never reference entities or aggregates
///
/// Note: For simple single-value VOs, prefer sealed record with a constructor
/// validation directly (see TenantId, Money). Use this base class only when
/// you need custom equality across more than one component.
/// </summary>
public abstract class ValueObject : IEquatable<ValueObject>
{
    /// <summary>
    /// Returns the ordered sequence of values that define equality for this VO.
    /// Every meaningful property must be included.
    /// </summary>
    protected abstract IEnumerable<object?> GetEqualityComponents();

    /// <inheritdoc />
    public bool Equals(ValueObject? other)
    {
        if (other is null) return false;
        if (GetType() != other.GetType()) return false;
        return GetEqualityComponents()
            .SequenceEqual(other.GetEqualityComponents());
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) =>
        obj is ValueObject vo && Equals(vo);

    /// <inheritdoc />
    public override int GetHashCode() =>
        GetEqualityComponents()
            .Aggregate(0, (hash, component) =>
                HashCode.Combine(hash, component?.GetHashCode() ?? 0));

    /// <summary>Two value objects are equal when all components are equal.</summary>
    public static bool operator ==(ValueObject? left, ValueObject? right) =>
        left?.Equals(right) ?? right is null;

    /// <summary>Two value objects are not equal when any component differs.</summary>
    public static bool operator !=(ValueObject? left, ValueObject? right) =>
        !(left == right);
}
