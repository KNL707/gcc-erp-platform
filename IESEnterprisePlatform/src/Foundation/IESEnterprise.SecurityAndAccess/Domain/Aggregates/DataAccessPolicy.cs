using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.DomainEvents;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Domain.Aggregates;

/// <summary>
/// Links a User to a DataAccessPolicy.
/// Not an aggregate root — owned and navigated through User.
///
/// Navigation property:
///   Policy — the DataAccessPolicy this link refers to.
///   Populated via ThenInclude(udap => udap.Policy) — null if not eagerly loaded.
///   Token endpoint reads Policy.AllowedBusinessUnitIds to emit:
///     "bu_id"       → primary BU for the session
///     "allowed_bus" → comma-separated list of all accessible BU Guids (issue #44)
/// </summary>
public sealed class UserDataAccessPolicy : Entity<UserDataAccessPolicyId>
{
    private UserDataAccessPolicy() : base(new UserDataAccessPolicyId(Guid.NewGuid())) { }

    public UserId UserId { get; private set; } = null!;
    public DataAccessPolicyId DataAccessPolicyId { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    public DateTimeOffset AssignedAt { get; private set; }

    /// <summary>
    /// EF navigation to the DataAccessPolicy aggregate.
    /// Populated via ThenInclude(udap => udap.Policy) — null if not eagerly loaded.
    /// </summary>
    public DataAccessPolicy? Policy { get; private set; }

    internal static UserDataAccessPolicy Create(
        UserId userId,
        DataAccessPolicyId dataAccessPolicyId,
        TenantId tenantId)
    {
        return new UserDataAccessPolicy
        {
            Id = UserDataAccessPolicyId.New(),
            UserId = userId,
            DataAccessPolicyId = dataAccessPolicyId,
            TenantId = tenantId,
            AssignedAt = DateTimeOffset.UtcNow
        };
    }
}

// ─── DataAccessPolicy ────────────────────────────────────────────────────────

/// <summary>
/// Defines a data access rule scoped to specific Business Units and Legal Entities.
///
/// Invariants:
///   - Name must be unique within the tenant.
///   - Empty AllowedBusinessUnitIds / AllowedLegalEntityIds means unrestricted access.
///   - ContextName identifies the bounded context this policy governs.
/// </summary>
public sealed class DataAccessPolicy : AggregateRoot<DataAccessPolicyId>
{
    private DataAccessPolicy() : base(new DataAccessPolicyId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public string? ContextName { get; private set; }

    public AllowedBusinessUnitList AllowedBusinessUnitIds { get; private set; } = null!;
    public AllowedLegalEntityList AllowedLegalEntityIds { get; private set; } = null!;

    public static DataAccessPolicy Create(
        TenantId tenantId,
        string name,
        string? contextName,
        IEnumerable<Guid> allowedBusinessUnitIds,
        IEnumerable<Guid> allowedLegalEntityIds,
        string? description = null)
    {
        if (tenantId is null) throw new ArgumentNullException(nameof(tenantId));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        return new DataAccessPolicy
        {
            Id = DataAccessPolicyId.New(),
            TenantId = tenantId,
            Name = name.Trim(),
            Description = description?.Trim(),
            ContextName = contextName?.Trim(),
            AllowedBusinessUnitIds = AllowedBusinessUnitList.From(allowedBusinessUnitIds),
            AllowedLegalEntityIds = AllowedLegalEntityList.From(allowedLegalEntityIds)
        };
    }

    public void Update(
        string name,
        string? contextName,
        IEnumerable<Guid> allowedBusinessUnitIds,
        IEnumerable<Guid> allowedLegalEntityIds,
        string? description = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        Name = name.Trim();
        ContextName = contextName?.Trim();
        Description = description?.Trim();
        AllowedBusinessUnitIds = AllowedBusinessUnitList.From(allowedBusinessUnitIds);
        AllowedLegalEntityIds = AllowedLegalEntityList.From(allowedLegalEntityIds);

        RaiseDomainEvent(new DataAccessPolicyUpdated(Id, TenantId, DateTimeOffset.UtcNow));
    }
}