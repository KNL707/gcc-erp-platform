using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.DomainEvents;
using IESEnterprise.SecurityAndAccess.Domain.Exceptions;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Domain.Aggregates;

/// <summary>
/// A named human SecurityPrincipal with credentials to access the platform.
/// Always belongs to exactly one Tenant.
///
/// Invariants:
/// - Email must be unique within a Tenant
/// - A deactivated User cannot be assigned new roles
/// - A User cannot hold the same ApplicationRole in the same BusinessUnit twice
/// - RoleAssignments are always BU-scoped — no global roles (ADR-007)
/// </summary>
public sealed class User : AggregateRoot<UserId>
{
    private readonly List<RoleAssignment> _roleAssignments = [];

    /// <summary>The Tenant this User belongs to.</summary>
    public TenantId TenantId { get; private set; } = null!;

    /// <summary>The user's email address. Unique within the Tenant.</summary>
    public string Email { get; private set; } = null!;

    /// <summary>The user's display name.</summary>
    public string FullName { get; private set; } = null!;

    /// <summary>Whether this User account is active.</summary>
    public bool IsActive { get; private set; }

    /// <summary>The UTC date-time when this User was created.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>All BU-scoped role assignments for this User.</summary>
    public IReadOnlyList<RoleAssignment> RoleAssignments => _roleAssignments.AsReadOnly();

    // EF Core constructor
    private User() : base(new UserId(Guid.NewGuid())) { }

    private User(UserId id, TenantId tenantId, string email, string fullName) : base(id)
    {
        TenantId  = tenantId;
        Email     = email;
        FullName  = fullName;
        IsActive  = true;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Creates a new active User within a Tenant.</summary>
    public static User Create(TenantId tenantId, string email, string fullName)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw new ArgumentException($"'{email}' is not a valid email.", nameof(email));
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("Full name is required.", nameof(fullName));

        var user = new User(
            UserId.New(), tenantId,
            email.Trim().ToLowerInvariant(),
            fullName.Trim());

        user.RaiseDomainEvent(new UserCreated(
            user.Id.Value, tenantId.Value, email, DateTimeOffset.UtcNow));

        return user;
    }

    /// <summary>
    /// Assigns an ApplicationRole to this User for a specific BusinessUnit.
    /// ADR-007: RoleAssignment is always BU-scoped. No global roles.
    /// </summary>
    public void AssignRole(RoleId roleId, BusinessUnitId businessUnitId)
    {
        if (!IsActive)
            throw new SecurityDomainException(
                $"Cannot assign role to deactivated User '{Email}'.");

        if (_roleAssignments.Any(r =>
            r.RoleId == roleId && r.BusinessUnitId == businessUnitId))
            throw new SecurityDomainException(
                $"User '{Email}' already has this role in BusinessUnit '{businessUnitId}'.");

        var assignment = new RoleAssignment(Id, roleId, businessUnitId);
        _roleAssignments.Add(assignment);

        RaiseDomainEvent(new RoleAssignmentGranted(
            Id.Value, TenantId.Value, roleId.Value,
            businessUnitId.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>Removes a role assignment from this User.</summary>
    public void RevokeRole(RoleId roleId, BusinessUnitId businessUnitId)
    {
        var assignment = _roleAssignments
            .FirstOrDefault(r =>
                r.RoleId == roleId && r.BusinessUnitId == businessUnitId)
            ?? throw new SecurityDomainException(
                $"User '{Email}' does not have this role in BusinessUnit '{businessUnitId}'.");

        _roleAssignments.Remove(assignment);

        RaiseDomainEvent(new RoleAssignmentRevoked(
            Id.Value, TenantId.Value, roleId.Value,
            businessUnitId.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>Deactivates the User. All sessions will be invalidated.</summary>
    public void Deactivate()
    {
        if (!IsActive)
            throw new SecurityDomainException($"User '{Email}' is already deactivated.");

        IsActive = false;
    }

    /// <summary>Reactivates a deactivated User.</summary>
    public void Reactivate()
    {
        if (IsActive)
            throw new SecurityDomainException($"User '{Email}' is already active.");

        IsActive = true;
    }
}

/// <summary>
/// The binding of an ApplicationRole to a User for a specific BusinessUnit scope.
/// This is a value object owned by the User aggregate — not a standalone aggregate.
/// ADR-007: Every RoleAssignment is BU-scoped. No enterprise-wide roles.
/// </summary>
public sealed class RoleAssignment
{
    public UserId UserId { get; }
    public RoleId RoleId { get; }
    public BusinessUnitId BusinessUnitId { get; }
    public DateTimeOffset AssignedAt { get; }

    public RoleAssignment(UserId userId, RoleId roleId, BusinessUnitId businessUnitId)
    {
        UserId         = userId;
        RoleId         = roleId;
        BusinessUnitId = businessUnitId;
        AssignedAt     = DateTimeOffset.UtcNow;
    }

    // EF Core constructor
    private RoleAssignment() 
    { 
        UserId = null!; 
        RoleId = null!; 
        BusinessUnitId = null!; 
    }
}
