using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Domain.Aggregates;

/// <summary>
/// Links a User to an ApplicationRole (tenant-global, not BU-scoped).
/// BU access is controlled separately via UserDataAccessPolicy.
/// Not an aggregate root — owned and navigated through User.
///
/// Navigation property:
///   Role — the ApplicationRole this assignment refers to.
///   Populated when the query uses .Include(u => u.RoleAssignments).ThenInclude(ra => ra.Role).
///   This is a read-only navigation; do NOT set it from application code.
///   EF hydrates it from the FK relationship defined in ApplicationRoleConfiguration.
///
/// NOTE: Do NOT add a reverse navigation (_userAssignments) on ApplicationRole.
///   ApplicationRoleConfiguration.HasOne<ApplicationRole>().WithMany() uses no
///   navigation argument deliberately. Adding a collection on ApplicationRole causes
///   EF convention scanning to register a second independent relationship, generating
///   a phantom "ApplicationRoleId1" FK column that does not exist in the DB.
/// </summary>
public sealed class UserRoleAssignment : Entity<UserRoleAssignmentId>
{
    private UserRoleAssignment() : base(new UserRoleAssignmentId(Guid.NewGuid())) { }

    public UserId UserId { get; private set; } = null!;
    public ApplicationRoleId RoleId { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    public DateTimeOffset AssignedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    // Backing field for RevokedBy — stored as raw Guid in the column,
    // exposed as UserId VO on the property.
    private Guid? _revokedByRaw;
    public UserId? RevokedBy
    {
        get => _revokedByRaw.HasValue ? new UserId(_revokedByRaw.Value) : null;
        private set => _revokedByRaw = value?.Value;
    }

    /// <summary>
    /// EF navigation to the ApplicationRole.
    /// Populated via ThenInclude(ra => ra.Role) — null if not eagerly loaded.
    /// Token endpoint reads ra.Role.Name to emit the role name (not Guid) as the
    /// JWT "role" claim value, which is what ClaimsPrincipal.IsInRole() matches against.
    /// </summary>
    public ApplicationRole? Role { get; private set; }

    internal static UserRoleAssignment Create(
        UserId userId,
        ApplicationRoleId roleId,
        TenantId tenantId)
    {
        return new UserRoleAssignment
        {
            Id = UserRoleAssignmentId.New(),
            UserId = userId,
            RoleId = roleId,
            TenantId = tenantId,
            AssignedAt = DateTimeOffset.UtcNow
        };
    }

    public void Revoke(UserId revokedByUserId)
    {
        if (RevokedAt.HasValue) return; // idempotent
        RevokedAt = DateTimeOffset.UtcNow;
        RevokedBy = revokedByUserId;
    }
}

// ─── ApplicationRole ─────────────────────────────────────────────────────────

/// <summary>
/// A named collection of Permissions scoped to a module.
/// Examples: SalesManager, AccountManager, FinancialController.
///
/// Invariants:
///   - Role name must be unique within the tenant (enforced by repository)
///   - System roles (seeded at provisioning) cannot be deleted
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

    // NOTE: No reverse navigation collection (_userAssignments) — see class doc above.

    /// <summary>
    /// Creates a new ApplicationRole.
    /// Parameter order: tenantId, name, contextName, description, isSystemRole, permissions.
    /// Named parameters are preferred at call sites to prevent argument-order bugs.
    /// </summary>
    public static ApplicationRole Create(
        TenantId tenantId,
        string name,
        string contextName,
        string? description = null,
        bool isSystemRole = false,
        IEnumerable<string>? permissions = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));
        if (string.IsNullOrWhiteSpace(contextName))
            throw new ArgumentException("ContextName is required.", nameof(contextName));

        return new ApplicationRole
        {
            Id = ApplicationRoleId.New(),
            TenantId = tenantId,
            Name = name.Trim(),
            Description = description?.Trim() ?? string.Empty,
            ContextName = contextName.Trim(),
            IsSystemRole = isSystemRole,
            Permissions = PermissionSet.From(permissions ?? Enumerable.Empty<string>())
        };
    }

    public void Update(
        string name,
        string contextName,
        string? description = null,
        IEnumerable<string>? permissions = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));
        if (string.IsNullOrWhiteSpace(contextName))
            throw new ArgumentException("ContextName is required.", nameof(contextName));

        Name = name.Trim();
        ContextName = contextName.Trim();
        Description = description?.Trim() ?? string.Empty;

        if (permissions is not null)
            Permissions = PermissionSet.From(permissions);
    }
}