namespace IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

/// <summary>
/// Strongly-typed identifier for the Tenant aggregate.
/// Wraps a GUID to prevent primitive obsession and
/// accidental assignment of wrong IDs.
/// </summary>
public sealed record TenantId
{
    public Guid Value { get; }

    public TenantId(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException(
                "TenantId cannot be an empty GUID.", nameof(value));
        Value = value;
    }

    public static TenantId New() => new(Guid.NewGuid());

    public static TenantId Parse(string value)
    {
        if (!Guid.TryParse(value, out var guid))
            throw new ArgumentException(
                $"'{value}' is not a valid TenantId.", nameof(value));
        return new TenantId(guid);
    }

    /// <summary>
    /// Converts to the SharedKernel TenantId used across the platform.
    /// </summary>
    public SharedKernel.Domain.ValueObjects.TenantId ToSharedKernelTenantId() =>
        new(Value);

    public override string ToString() => Value.ToString();
}
