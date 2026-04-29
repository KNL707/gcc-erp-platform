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
public sealed record RoleId
{
    public Guid Value { get; }
    public RoleId(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("RoleId cannot be empty.", nameof(value));
        Value = value;
    }
    public static RoleId New() => new(Guid.NewGuid());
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
/// An atomic capability: Resource + Action.
/// Format: "Resource:Action" (e.g. "Opportunity:Create", "Invoice:Post").
/// Immutable after definition — new capabilities require new Permission records.
/// ADR-007: BU-scoped role assignments.
/// </summary>
public sealed record Permission
{
    public string Resource { get; }
    public string Action { get; }
    public string Value => $"{Resource}:{Action}";

    public Permission(string resource, string action)
    {
        if (string.IsNullOrWhiteSpace(resource))
            throw new ArgumentException("Resource is required.", nameof(resource));
        if (string.IsNullOrWhiteSpace(action))
            throw new ArgumentException("Action is required.", nameof(action));

        Resource = resource.Trim();
        Action   = action.Trim();
    }

    /// <summary>Parses a permission from "Resource:Action" format.</summary>
    public static Permission Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || !value.Contains(':'))
            throw new ArgumentException(
                $"Permission '{value}' must be in 'Resource:Action' format.", nameof(value));

        var parts = value.Split(':', 2);
        return new Permission(parts[0], parts[1]);
    }

    /// <summary>Returns true when this permission matches a wildcard or exact permission string.</summary>
    public bool Satisfies(string required)
    {
        if (Value == "*:*") return true;
        var req = Parse(required);
        if (Resource == "*") return true;
        if (Resource != req.Resource) return false;
        return Action == "*" || Action == req.Action;
    }

    public override string ToString() => Value;
}
