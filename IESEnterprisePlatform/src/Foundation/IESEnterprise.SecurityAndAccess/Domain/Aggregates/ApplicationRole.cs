using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.DomainEvents;
using IESEnterprise.SecurityAndAccess.Domain.Exceptions;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Domain.Aggregates;

/// <summary>
/// A named collection of Permissions scoped to a module.
/// Examples: SalesManager, AccountManager, FinancialController.
///
/// Invariants:
/// - Role name must be unique within the platform (enforced by repository)
/// - Permissions are immutable after definition — new capabilities need new Permission records
/// - System roles (seeded at provisioning) cannot be deleted
/// - Custom roles are not supported in Phase 1 (tenants use pre-defined roles only)
/// </summary>
/// <summary>
/// Links a User to an ApplicationRole scoped to a specific BusinessUnit (ADR-007).
/// Not an aggregate root — owned and navigated through User.
/// </summary>
public sealed class UserRoleAssignment : Entity<UserRoleAssignmentId>
{
    private UserRoleAssignment() : base(new UserRoleAssignmentId(Guid.NewGuid())) { }

    public UserId UserId { get; private set; } = null!;
    public ApplicationRoleId RoleId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public TenantId TenantId { get; private set; } = null!;
    public DateTimeOffset AssignedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }
    public Guid? RevokedBy { get; private set; }

    /// <summary>Null means no data access policy restriction for this specific assignment.</summary>
    public DataAccessPolicyId? DataAccessPolicyId { get; private set; }

    internal static UserRoleAssignment Create(
        UserId userId,
        ApplicationRoleId roleId,
        TenantId tenantId,
        Guid businessUnitId)
    {
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException(
                "BusinessUnitId is required for role assignments (ADR-007).", nameof(businessUnitId));

        return new UserRoleAssignment
        {
            Id = UserRoleAssignmentId.New(),
            UserId = userId,
            RoleId = roleId,
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            AssignedAt = DateTimeOffset.UtcNow
        };
    }

    public void AttachDataAccessPolicy(DataAccessPolicyId policyId)
    {
        DataAccessPolicyId = policyId;
    }
}

// ─── ApplicationRole ─────────────────────────────────────────────────────────

/// <summary>
/// Represents a named role with a set of permission claims.
/// System roles are seeded at tenant provisioning; custom roles may be added by admins.
/// </summary>
public sealed class ApplicationRole : AggregateRoot<ApplicationRoleId>
{
    private ApplicationRole() : base(new ApplicationRoleId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public string ContextName { get; private set; } = null!;
    public bool IsSystemRole { get; private set; }
    public PermissionSet Permissions { get; private set; } = null!;

    public static ApplicationRole Create(
        TenantId tenantId,
        string name,
        string description,
        string contextName,
        bool isSystemRole,
        IEnumerable<string> permissions)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Name is required.", nameof(name));
        if (string.IsNullOrWhiteSpace(contextName)) throw new ArgumentException("ContextName is required.", nameof(contextName));

        return new ApplicationRole
        {
            Id = ApplicationRoleId.New(),
            TenantId = tenantId,
            Name = name.Trim(),
            Description = description?.Trim() ?? string.Empty,
            ContextName = contextName.Trim(),
            IsSystemRole = isSystemRole,
            Permissions = PermissionSet.From(permissions)
        };
    }

    public void UpdatePermissions(IEnumerable<string> newPermissions)
    {
        if (IsSystemRole)
            throw new InvalidOperationException("System role permissions cannot be modified.");

        Permissions = PermissionSet.From(newPermissions);
    }
}