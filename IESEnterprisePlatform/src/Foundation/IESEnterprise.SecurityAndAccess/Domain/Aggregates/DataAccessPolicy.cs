using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.DomainEvents;
using IESEnterprise.SecurityAndAccess.Domain.Exceptions;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Domain.Aggregates;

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
// ─── UserDataAccessPolicy (owned entity / junction) ──────────────────────────

/// <summary>
/// Links a User to a DataAccessPolicy. Stored in a separate EF-owned collection.
/// </summary>
public sealed class UserDataAccessPolicy : Entity<DataAccessPolicyId>
{
    private UserDataAccessPolicy() : base(new DataAccessPolicyId(Guid.NewGuid())) { }

    public UserId UserId { get; private set; } = null!;
    public DataAccessPolicyId PolicyId { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    public DateTimeOffset AssignedAt { get; private set; }

    internal static UserDataAccessPolicy Create(UserId userId, DataAccessPolicyId policyId, TenantId tenantId)
    {
        return new UserDataAccessPolicy
        {
            Id = DataAccessPolicyId.New(),
            UserId = userId,
            PolicyId = policyId,
            TenantId = tenantId,
            AssignedAt = DateTimeOffset.UtcNow
        };
    }
}

// ─── DataAccessPolicy ────────────────────────────────────────────────────────

/// <summary>
/// Defines which Business Units and Legal Entities a user can see.
/// Assigned to users to restrict data visibility (defence in depth on top of role permissions).
/// Empty allowed lists = unrestricted within the tenant.
/// </summary>
public sealed class DataAccessPolicy : AggregateRoot<DataAccessPolicyId>
{
    private DataAccessPolicy() : base(new DataAccessPolicyId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public string Name { get; private set; } = null!;

    /// <summary>
    /// Empty = all business units allowed. Non-empty = restricted to listed IDs.
    /// </summary>
    public AllowedBusinessUnitList AllowedBusinessUnitIds { get; private set; } = null!;

    /// <summary>
    /// Empty = all legal entities allowed. Non-empty = restricted to listed IDs.
    /// </summary>
    public AllowedLegalEntityList AllowedLegalEntityIds { get; private set; } = null!;

    public static DataAccessPolicy Create(
        TenantId tenantId,
        string name,
        IEnumerable<Guid>? allowedBusinessUnitIds = null,
        IEnumerable<Guid>? allowedLegalEntityIds = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Name is required.", nameof(name));

        var policy = new DataAccessPolicy
        {
            Id = DataAccessPolicyId.New(),
            TenantId = tenantId,
            Name = name.Trim(),
            AllowedBusinessUnitIds = allowedBusinessUnitIds is not null
                ? AllowedBusinessUnitList.From(allowedBusinessUnitIds)
                : AllowedBusinessUnitList.Empty(),
            AllowedLegalEntityIds = allowedLegalEntityIds is not null
                ? AllowedLegalEntityList.From(allowedLegalEntityIds)
                : AllowedLegalEntityList.Empty()
        };

        policy.RaiseDomainEvent(new DataAccessPolicyCreated(policy.Id, tenantId, policy.Name, DateTimeOffset.UtcNow));
        return policy;
    }

    public void Update(
        string name,
        IEnumerable<Guid> allowedBusinessUnitIds,
        IEnumerable<Guid> allowedLegalEntityIds)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Name is required.", nameof(name));

        Name = name.Trim();
        AllowedBusinessUnitIds = AllowedBusinessUnitList.From(allowedBusinessUnitIds);
        AllowedLegalEntityIds = AllowedLegalEntityList.From(allowedLegalEntityIds);

        RaiseDomainEvent(new DataAccessPolicyUpdated(Id, TenantId, DateTimeOffset.UtcNow));
    }
}