using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

/// <summary>Strongly-typed identifier for the User aggregate.</summary>
public sealed record UserId
{
    public Guid Value { get; }
    public UserId(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(value));
        Value = value;
    }
    public static UserId New() => new(Guid.NewGuid());
    public static UserId Parse(string value) =>
        Guid.TryParse(value, out var g)
            ? new UserId(g)
            : throw new ArgumentException($"'{value}' is not a valid UserId.", nameof(value));
    public override string ToString() => Value.ToString();
}

/// <summary>Strongly-typed identifier for the ApplicationRole aggregate.</summary>
public sealed record ApplicationRoleId
{
    public Guid Value { get; }
    public ApplicationRoleId(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("ApplicationRoleId cannot be empty.", nameof(value));
        Value = value;
    }
    public static ApplicationRoleId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString();
}

public sealed record UserRoleAssignmentId(Guid Value)
{
    public static UserRoleAssignmentId New() => new(Guid.NewGuid());
}

public sealed record DataAccessPolicyId(Guid Value)
{
    public static DataAccessPolicyId New() => new(Guid.NewGuid());
}
public sealed record UserDataAccessPolicyId(Guid Value)
{
    public static UserDataAccessPolicyId New() => new(Guid.NewGuid());
    public static UserDataAccessPolicyId Parse(string value) => new(Guid.Parse(value));
    public override string ToString() => Value.ToString();
}


/// <summary>Strongly-typed identifier for a BusinessUnit in the security context.</summary>
public sealed record BusinessUnitId
{
    public Guid Value { get; }
    public BusinessUnitId(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("BusinessUnitId cannot be empty.", nameof(value));
        Value = value;
    }
    public static BusinessUnitId Parse(string value) =>
        Guid.TryParse(value, out var g)
            ? new BusinessUnitId(g)
            : throw new ArgumentException($"'{value}' is not a valid BusinessUnitId.", nameof(value));
    public override string ToString() => Value.ToString();
}

/// <summary>
/// Represents a hashed credential pair — never stores the plaintext password.
/// </summary>
public sealed class HashedCredential : ValueObject
{
    public string Hash { get; }
    public PasswordHashAlgorithm Algorithm { get; }

    private HashedCredential(string hash, PasswordHashAlgorithm algorithm)
    {
        Hash = hash;
        Algorithm = algorithm;
    }

    /// <summary>
    /// Creates a hashed credential using PBKDF2 via ASP.NET Core PasswordHasher conventions.
    /// The actual hashing is performed by the application layer — this VO just wraps the result.
    /// </summary>
    public static HashedCredential From(string hash, PasswordHashAlgorithm algorithm = PasswordHashAlgorithm.Pbkdf2)
    {
        if (string.IsNullOrWhiteSpace(hash))
            throw new ArgumentException("Password hash must not be empty.", nameof(hash));

        return new HashedCredential(hash, algorithm);
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Hash;
        yield return Algorithm;
    }
}
/// <summary>
/// An atomic capability: Resource + Action.
/// Format: "Resource:Action" (e.g. "Opportunity:Create", "Invoice:Post").
/// Immutable after definition — new capabilities require new Permission records.
/// ADR-007: BU-scoped role assignments.
/// </summary>
/// <summary>
/// Permissions list stored as a JSON-serialised comma-separated string on ApplicationRole.
/// Example: "Opportunity:*,Quote:Create,Quote:Read"
/// </summary>
public sealed class PermissionSet : ValueObject
{
    private readonly IReadOnlyList<string> _permissions;

    public IReadOnlyList<string> Permissions => _permissions;

    private PermissionSet(IReadOnlyList<string> permissions)
    {
        _permissions = permissions;
    }

    public static PermissionSet Empty() => new([]);



    public static PermissionSet From(IEnumerable<string> permissions)
    {
        var list = permissions
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim())
            .Distinct()
            .OrderBy(p => p)
            .ToList();

        return new PermissionSet(list);
    }

    public static PermissionSet FromRaw(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return Empty();

        var parts = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return From(parts);
    }

    public string ToRaw() => string.Join(",", _permissions);

    public bool Satisfies(string requiredPermission)
    {
        if (string.IsNullOrWhiteSpace(requiredPermission))
            return false;

        // Universal superadmin match — a role holding the literal "*:*" permission
        // satisfies any check. Checked first, before resource-specific wildcard
        // logic below, so it short-circuits cheaply for the common non-superadmin case.
        if (_permissions.Contains("*:*", StringComparer.OrdinalIgnoreCase))
            return true;

        // Wildcard: "Opportunity:*" satisfies "Opportunity:Read"
        var parts = requiredPermission.Split(':');
        if (parts.Length == 2)
        {
            var wildcardKey = $"{parts[0]}:*";
            if (_permissions.Contains(wildcardKey, StringComparer.OrdinalIgnoreCase))
                return true;
        }

        return _permissions.Contains(requiredPermission, StringComparer.OrdinalIgnoreCase);
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        foreach (var p in _permissions)
            yield return p;
    }
}
/// <summary>
/// Allowed business unit IDs stored as comma-separated Guids on DataAccessPolicy.
/// </summary>
public sealed class AllowedBusinessUnitList : ValueObject
{
    public IReadOnlyList<Guid> Ids { get; private set; } = null!;

    // Parameterless constructor for EF Core
    private AllowedBusinessUnitList()
    {
        Ids = Array.Empty<Guid>();
    }

    public AllowedBusinessUnitList(IEnumerable<Guid> ids)
    {
        Ids = ids?.ToList().AsReadOnly() ?? new List<Guid>().AsReadOnly();
    }

    public static AllowedBusinessUnitList Empty() => new AllowedBusinessUnitList();

    public static AllowedBusinessUnitList From(IEnumerable<Guid> ids) => new AllowedBusinessUnitList(ids);

    public static AllowedBusinessUnitList FromRaw(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return Empty();

        var ids = raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
                     .Select(Guid.Parse)
                     .ToList();
        return new AllowedBusinessUnitList(ids);
    }

    public string ToRaw()
    {
        if (Ids == null || !Ids.Any()) return string.Empty;
        return string.Join(",", Ids);
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return string.Join(",", Ids ?? Enumerable.Empty<Guid>());
    }
}

public sealed class AllowedLegalEntityList : ValueObject
{
    public IReadOnlyList<Guid> Ids { get; private set; } = null!;

    // Parameterless constructor for EF Core
    private AllowedLegalEntityList()
    {
        Ids = Array.Empty<Guid>();
    }

    public AllowedLegalEntityList(IEnumerable<Guid> ids)
    {
        Ids = ids?.ToList().AsReadOnly() ?? new List<Guid>().AsReadOnly();
    }

    public static AllowedLegalEntityList Empty() => new AllowedLegalEntityList();

    public static AllowedLegalEntityList From(IEnumerable<Guid> ids) => new AllowedLegalEntityList(ids);

    public static AllowedLegalEntityList FromRaw(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return Empty();

        var ids = raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
                     .Select(Guid.Parse)
                     .ToList();
        return new AllowedLegalEntityList(ids);
    }

    public string ToRaw()
    {
        if (Ids == null || !Ids.Any()) return string.Empty;
        return string.Join(",", Ids);
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return string.Join(",", Ids ?? Enumerable.Empty<Guid>());
    }
}
