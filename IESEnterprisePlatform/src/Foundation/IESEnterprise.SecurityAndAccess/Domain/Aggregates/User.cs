using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.DomainEvents;
using IESEnterprise.SecurityAndAccess.Domain.Exceptions;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Domain.Aggregates;

// ─── User ─────────────────────────────────────────────────────────────────────

/// <summary>
/// Represents a platform user within a tenant.
/// Tied to the OpenIddict subject — UserId.Value is the OpenIddict subject claim.
/// Role assignments are tenant-global; Business Unit scope is controlled via DataAccessPolicies.
/// </summary>
public sealed class User : AggregateRoot<UserId>
{
    // ── EF private constructor ────────────────────────────────────────────────
    private User() : base(new UserId(Guid.NewGuid())) { }

    // ── Properties ────────────────────────────────────────────────────────────
    public TenantId TenantId { get; private set; } = null!;
    public string Email { get; private set; } = null!;
    public string FullName { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public HashedCredential PasswordCredential { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public string? PasswordHash { get; private set; }
    public string? PasswordHashAlgorithm { get; private set; }
    public DateTimeOffset? LastLoginAt { get; private set; }
    public DateTimeOffset? LastModifiedAt { get; private set; }
    public DateTimeOffset? DeactivatedAt { get; private set; }
    public Guid? DeactivatedBy { get; private set; }

    // ── Navigation ────────────────────────────────────────────────────────────
    // Read-only exposure; EF hydrates the backing list.
    private readonly List<UserRoleAssignment> _roleAssignments = [];
    public IReadOnlyList<UserRoleAssignment> RoleAssignments => _roleAssignments.AsReadOnly();

    private readonly List<UserDataAccessPolicy> _dataAccessPolicies = [];
    public IReadOnlyList<UserDataAccessPolicy> DataAccessPolicies => _dataAccessPolicies.AsReadOnly();

    // ── Factory ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a new user. The password is already hashed by the application layer.
    /// </summary>
    public static User Create(
        TenantId tenantId,
        string email,
        string fullName,
        HashedCredential passwordCredential)
    {
        if (tenantId is null) throw new ArgumentNullException(nameof(tenantId));
        if (string.IsNullOrWhiteSpace(email)) throw new ArgumentException("Email is required.", nameof(email));
        if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("FullName is required.", nameof(fullName));

        var user = new User
        {
            Id = UserId.New(),
            TenantId = tenantId,
            Email = email.Trim().ToLowerInvariant(),
            FullName = fullName.Trim(),
            IsActive = true,
            PasswordCredential = passwordCredential,
            CreatedAt = DateTimeOffset.UtcNow
        };

        user.RaiseDomainEvent(new UserCreated(user.Id, tenantId, user.Email, user.FullName, user.CreatedAt));
        return user;
    }

    // ── Behaviour ─────────────────────────────────────────────────────────────

    public void Deactivate()
    {
        if (!IsActive)
            throw new UserAlreadyDeactivatedDomainException(Id.Value);

        IsActive = false;
        RaiseDomainEvent(new UserDeactivated(Id, TenantId, DateTimeOffset.UtcNow));
    }

    public void Reactivate()
    {
        if (IsActive)
            throw new UserAlreadyActiveDomainException(Id.Value);

        IsActive = true;
        RaiseDomainEvent(new UserReactivated(Id, TenantId, DateTimeOffset.UtcNow));
    }

    public void UpdateFullName(string newFullName)
    {
        if (string.IsNullOrWhiteSpace(newFullName))
            throw new ArgumentException("FullName is required.", nameof(newFullName));

        var trimmed = newFullName.Trim();
        if (trimmed == FullName) return;

        var old = FullName;
        FullName = trimmed;
        RaiseDomainEvent(new UserFullNameUpdated(Id, TenantId, old, FullName, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Replaces the stored credential with a new hash. Current password verification
    /// is handled by the application layer before calling this method.
    /// </summary>
    public void ChangePassword(HashedCredential newCredential)
    {
        PasswordCredential = newCredential;
        RaiseDomainEvent(new UserPasswordChanged(Id, TenantId, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Administrative password reset — no current password required.
    /// </summary>
    public void ResetPassword(HashedCredential newCredential)
    {
        PasswordCredential = newCredential;
        RaiseDomainEvent(new UserPasswordReset(Id, TenantId, DateTimeOffset.UtcNow));
    }

    // ── Role Assignment ───────────────────────────────────────────────────────

    /// <summary>
    /// Assigns a global role to the user. BU scope is controlled separately via DataAccessPolicies.
    /// </summary>
    public UserRoleAssignment AssignRole(ApplicationRoleId roleId)
    {
        // Natural key idempotency: same active role is a duplicate
        var existing = _roleAssignments.FirstOrDefault(
            ra => ra.RoleId == roleId && ra.RevokedAt == null);

        if (existing is not null)
            throw new RoleAlreadyAssignedDomainException(Id.Value, roleId.Value);

        var assignment = UserRoleAssignment.Create(Id, roleId, TenantId);
        _roleAssignments.Add(assignment);

        RaiseDomainEvent(new RoleAssignedToUser(
            assignment.Id, Id, roleId, TenantId, DateTimeOffset.UtcNow));

        return assignment;
    }

    /// <summary>
    /// Revokes a role from the user using the natural key (RoleId) and marks it as revoked (soft-delete).
    /// </summary>
    public void RevokeRole(ApplicationRoleId roleId, UserId revokedByUserId)
    {
        var assignment = _roleAssignments.FirstOrDefault(ra => ra.RoleId == roleId && ra.RevokedAt == null)
            ?? throw new RoleAssignmentNotFoundDomainException(roleId.Value);

        // Soft-delete: mark as revoked instead of removing from collection
        assignment.Revoke(revokedByUserId);

        RaiseDomainEvent(new RoleRevokedFromUser(
            assignment.Id, Id, roleId, TenantId, DateTimeOffset.UtcNow));
    }

    // ── Data Access Policy ────────────────────────────────────────────────────

    public UserDataAccessPolicy AssignDataAccessPolicy(DataAccessPolicyId policyId)
    {
        // Updated to use DataAccessPolicyId to match the updated entity
        var existing = _dataAccessPolicies.FirstOrDefault(p => p.DataAccessPolicyId == policyId);
        if (existing is not null)
            throw new DataAccessPolicyAlreadyAssignedDomainException(Id.Value, policyId.Value);

        var link = UserDataAccessPolicy.Create(Id, policyId, TenantId);
        _dataAccessPolicies.Add(link);

        RaiseDomainEvent(new DataAccessPolicyAssignedToUser(policyId, Id, TenantId, DateTimeOffset.UtcNow));
        return link;
    }

    public void RevokeDataAccessPolicy(DataAccessPolicyId policyId)
    {
        // Updated to use DataAccessPolicyId to match the updated entity
        var link = _dataAccessPolicies.FirstOrDefault(p => p.DataAccessPolicyId == policyId)
            ?? throw new DataAccessPolicyNotFoundDomainException(policyId.Value);

        _dataAccessPolicies.Remove(link);
        RaiseDomainEvent(new DataAccessPolicyRevokedFromUser(policyId, Id, TenantId, DateTimeOffset.UtcNow));
    }
}