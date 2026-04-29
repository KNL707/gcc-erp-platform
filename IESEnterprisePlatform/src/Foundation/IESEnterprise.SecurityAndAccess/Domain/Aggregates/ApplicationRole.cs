using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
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
public sealed class ApplicationRole : AggregateRoot<RoleId>
{
    private readonly List<Permission> _permissions = [];

    /// <summary>The unique name of this role (e.g. "SalesManager").</summary>
    public string Name { get; private set; } = null!;

    /// <summary>Human-readable description of this role's purpose.</summary>
    public string Description { get; private set; } = null!;

    /// <summary>The bounded context this role primarily applies to (e.g. "SalesManagement").</summary>
    public string ContextName { get; private set; } = null!;

    /// <summary>The permissions granted by this role.</summary>
    public IReadOnlyList<Permission> Permissions => _permissions.AsReadOnly();

    /// <summary>True for roles seeded at provisioning — cannot be deleted.</summary>
    public bool IsSystemRole { get; private set; }

    /// <summary>The TenantId this role belongs to. Null for platform-wide system roles.</summary>
    public Guid? TenantId { get; private set; }

    // EF Core constructor
    private ApplicationRole() : base(new RoleId(Guid.NewGuid())) { }

    private ApplicationRole(
        RoleId id,
        string name,
        string description,
        string contextName,
        bool isSystemRole,
        Guid? tenantId,
        IEnumerable<Permission> permissions) : base(id)
    {
        Name         = name;
        Description  = description;
        ContextName  = contextName;
        IsSystemRole = isSystemRole;
        TenantId     = tenantId;
        _permissions.AddRange(permissions);
    }

    /// <summary>Creates a new ApplicationRole.</summary>
    public static ApplicationRole Create(
        string name,
        string description,
        string contextName,
        IEnumerable<Permission> permissions,
        Guid? tenantId = null,
        bool isSystemRole = false)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Role name is required.", nameof(name));
        if (string.IsNullOrWhiteSpace(contextName))
            throw new ArgumentException("Context name is required.", nameof(contextName));

        var role = new ApplicationRole(
            RoleId.New(), name.Trim(), description.Trim(),
            contextName.Trim(), isSystemRole, tenantId,
            permissions);

        role.RaiseDomainEvent(new ApplicationRoleCreated(
            role.Id.Value, role.Name, role.ContextName, DateTimeOffset.UtcNow));

        return role;
    }

    /// <summary>Adds a permission to this role. Duplicate permissions are ignored.</summary>
    public void AddPermission(Permission permission)
    {
        if (_permissions.Any(p => p.Value == permission.Value))
            return;

        _permissions.Add(permission);
    }

    /// <summary>Removes a permission from this role.</summary>
    public void RemovePermission(Permission permission)
    {
        if (IsSystemRole)
            throw new SecurityDomainException(
                $"Cannot modify permissions on system role '{Name}'.");

        _permissions.RemoveAll(p => p.Value == permission.Value);
    }
}
