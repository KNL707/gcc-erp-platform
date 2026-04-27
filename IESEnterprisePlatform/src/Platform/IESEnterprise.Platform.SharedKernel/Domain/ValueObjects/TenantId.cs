namespace IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

/// <summary>
/// The immutable, globally unique identifier assigned to a Tenant at provisioning time.
/// Present on every aggregate, every domain event, and every log entry.
///
/// TenantId is an infrastructure concern carried as a value object.
/// Domain aggregates never inspect TenantId business logic —
/// it is used purely for isolation routing and observability.
/// </summary>
public sealed record TenantId
{
    /// <summary>The underlying GUID value.</summary>
    public Guid Value { get; }

    /// <summary>
    /// Initialises a TenantId with a validated GUID.
    /// </summary>
    /// <param name="value">Must not be Guid.Empty.</param>
    public TenantId(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException(
                "TenantId cannot be an empty GUID. A valid tenant identifier is required.",
                nameof(value));

        Value = value;
    }

    /// <summary>Creates a new random TenantId. Used only by Platform.Provisioning.</summary>
    public static TenantId New() => new(Guid.NewGuid());

    /// <summary>Parses a TenantId from a string representation of a GUID.</summary>
    /// <exception cref="ArgumentException">Thrown when the string is not a valid GUID.</exception>
    public static TenantId Parse(string value)
    {
        if (!Guid.TryParse(value, out var guid))
            throw new ArgumentException(
                $"'{value}' is not a valid TenantId — must be a GUID string.", nameof(value));

        return new TenantId(guid);
    }

    /// <summary>Attempts to parse a TenantId. Returns null on failure.</summary>
    public static TenantId? TryParse(string? value) =>
        Guid.TryParse(value, out var guid) && guid != Guid.Empty
            ? new TenantId(guid)
            : null;

    /// <inheritdoc />
    public override string ToString() => Value.ToString();
}
