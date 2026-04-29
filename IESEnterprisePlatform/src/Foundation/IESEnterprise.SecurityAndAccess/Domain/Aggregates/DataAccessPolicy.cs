using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Exceptions;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Domain.Aggregates;

/// <summary>
/// Strongly-typed identifier for DataAccessPolicy.
/// </summary>
public sealed record DataAccessPolicyId
{
    public Guid Value { get; }
    public DataAccessPolicyId(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("DataAccessPolicyId cannot be empty.", nameof(value));
        Value = value;
    }
    public static DataAccessPolicyId New() => new(Guid.NewGuid());
}

/// <summary>
/// A rule restricting which BusinessUnit or LegalEntity data
/// a SecurityPrincipal can access.
/// Enforced at query level via EF global query filter.
/// For Silo-tier tenants, Layer 1 (physical DB isolation) is the primary guard.
/// DataAccessPolicy provides fine-grained BU-level filtering within that.
///
/// Invariants:
/// - Must reference at least one BusinessUnit or LegalEntity
/// - Cannot be empty (no BusinessUnits AND no LegalEntities)
/// </summary>
public sealed class DataAccessPolicy : AggregateRoot<DataAccessPolicyId>
{
    private readonly List<Guid> _allowedBusinessUnitIds = [];
    private readonly List<Guid> _allowedLegalEntityIds  = [];

    /// <summary>The Tenant this policy belongs to.</summary>
    public TenantId TenantId { get; private set; } = null!;

    /// <summary>Human-readable name for this policy.</summary>
    public string Name { get; private set; } = null!;

    /// <summary>BusinessUnit IDs this policy grants access to.</summary>
    public IReadOnlyList<Guid> AllowedBusinessUnitIds => _allowedBusinessUnitIds.AsReadOnly();

    /// <summary>LegalEntity IDs this policy grants access to.</summary>
    public IReadOnlyList<Guid> AllowedLegalEntityIds => _allowedLegalEntityIds.AsReadOnly();

    // EF Core constructor
    private DataAccessPolicy() : base(new DataAccessPolicyId(Guid.NewGuid())) { }

    private DataAccessPolicy(
        DataAccessPolicyId id,
        TenantId tenantId,
        string name,
        IEnumerable<Guid> businessUnitIds,
        IEnumerable<Guid> legalEntityIds) : base(id)
    {
        TenantId = tenantId;
        Name     = name;
        _allowedBusinessUnitIds.AddRange(businessUnitIds);
        _allowedLegalEntityIds.AddRange(legalEntityIds);
        ValidateNotEmpty();
    }

    /// <summary>Creates a new DataAccessPolicy.</summary>
    public static DataAccessPolicy Create(
        TenantId tenantId,
        string name,
        IEnumerable<Guid> businessUnitIds,
        IEnumerable<Guid>? legalEntityIds = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Policy name is required.", nameof(name));

        return new DataAccessPolicy(
            DataAccessPolicyId.New(),
            tenantId,
            name.Trim(),
            businessUnitIds,
            legalEntityIds ?? []);
    }

    /// <summary>Returns true when the policy grants access to the specified BusinessUnit.</summary>
    public bool AllowsBusinessUnit(Guid businessUnitId) =>
        _allowedBusinessUnitIds.Contains(businessUnitId);

    /// <summary>Returns true when the policy grants access to the specified LegalEntity.</summary>
    public bool AllowsLegalEntity(Guid legalEntityId) =>
        _allowedLegalEntityIds.Contains(legalEntityId);

    private void ValidateNotEmpty()
    {
        if (_allowedBusinessUnitIds.Count == 0 && _allowedLegalEntityIds.Count == 0)
            throw new SecurityDomainException(
                "DataAccessPolicy must reference at least one BusinessUnit or LegalEntity.");
    }
}
