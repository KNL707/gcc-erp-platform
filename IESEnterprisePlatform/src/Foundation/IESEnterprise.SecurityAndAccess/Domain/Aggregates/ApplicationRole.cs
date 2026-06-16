using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Domain.Aggregates;

/// <summary>
/// Links a User to an ApplicationRole (tenant-global, not BU-scoped).
/// BU access is controlled separately via UserDataAccessPolicy.
/// Not an aggregate root — owned and navigated through User.
/// </summary>
public sealed class UserRoleAssignment : Entity<UserRoleAssignmentId>
{
    private UserRoleAssignment() : base(new UserRoleAssignmentId(Guid.NewGuid())) { }

    public UserId UserId { get; private set; } = null!;
    public ApplicationRoleId RoleId { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    public DateTimeOffset AssignedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    //public Guid? RevokedBy { get; private set; }
    private Guid? _revokedByRaw;
    public UserId? RevokedBy
    {
        get => _revokedByRaw.HasValue ? new UserId(_revokedByRaw.Value) : null;
        private set => _revokedByRaw = value?.Value;
    }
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

    // Add this method inside the UserRoleAssignment class in ApplicationRole.cs
    public void Revoke(UserId revokedByUserId)
    {
        if (RevokedAt.HasValue) return; // Already revoked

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
/// - Role name must be unique within the tenant (enforced by repository)
/// - Permissions are immutable after definition — new capabilities need new Permission records
/// - System roles (seeded at provisioning) cannot be deleted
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

    // NOTE: Do NOT add a reverse navigation collection (_userAssignments / UserAssignments) here.
    // ApplicationRoleConfiguration.HasOne<ApplicationRole>().WithMany() uses no navigation argument
    // deliberately. Adding a collection property causes EF convention scanning to register a second
    // independent relationship from ApplicationRole → UserRoleAssignment, which generates a second
    // FK column named "ApplicationRoleId1" that does not exist in the database → SqlException.

    public static ApplicationRole Create(
        TenantId tenantId,
        string name,
        string contextName,
        string? description = null,
        bool isSystemRole = false,
        IEnumerable<string>? permissions = null)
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
            Permissions = PermissionSet.From(permissions ?? Enumerable.Empty<string>())
        };
    }

    public void Update(
        string name,
        string contextName,
        string? description = null,
        IEnumerable<string>? permissions = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Name is required.", nameof(name));
        if (string.IsNullOrWhiteSpace(contextName)) throw new ArgumentException("ContextName is required.", nameof(contextName));

        Name = name.Trim();
        ContextName = contextName.Trim();
        Description = description?.Trim() ?? string.Empty;

        if (permissions is not null)
            Permissions = PermissionSet.From(permissions);
    }
}