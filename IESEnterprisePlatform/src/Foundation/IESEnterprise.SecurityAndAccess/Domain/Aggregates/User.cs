using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.DomainEvents;
using IESEnterprise.SecurityAndAccess.Domain.Exceptions;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using System.ComponentModel.DataAnnotations.Schema;

namespace IESEnterprise.SecurityAndAccess.Domain.Aggregates;

// --- User -----------------------------------------------------------------

/// <summary>
/// Represents a platform user within a tenant.
/// Tied to the OpenIddict subject - UserId.Value is the OpenIddict subject claim.
/// Role assignments are tenant-global; Business Unit scope is controlled via DataAccessPolicies.
/// </summary>
public sealed class User : AggregateRoot<UserId>
{
    // -- EF private constructor --
    private User() : base(new UserId(Guid.NewGuid())) { }

    // -- Properties --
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

    /// <summary>
    /// True when the user must change their password before continuing past
    /// login. Set true for admin users created via the OpsPortal
    /// "Create Initial Admin User" flow (TenantAdminSeeder.CreateAdminAsync
    /// with mustChangePassword: true) — those users receive a system-generated
    /// temporary password shown once and must not be able to keep using it
    /// indefinitely. Defaults to false for every other creation path
    /// (CreateUserHandler, AdminUserSeeder's demo tenant) — unchanged behavior.
    ///
    /// NOTE: this flag is stored correctly by this change but is NOT YET
    /// enforced at login. Enforcement requires touching GetLoginContextQuery /
    /// LoginContextDto / the POST /account/login/password handler in
    /// Api/Program.cs, none of which were available when this flag was added.
    /// See the follow-up task list for what's needed to close that loop.
    ///
    /// EF migration note (rule 5.24 — backward-compatible field expansion):
    /// this is a new REQUIRED bool, not nullable, because three-state logic
    /// isn't needed here. The migration must add it as
    /// `NOT NULL DEFAULT 0` (i.e. defaults every existing row to
    /// false, exactly the same as if the column had always existed) — not the
    /// nullable-with-null-meaning-unset pattern rule 5.24 uses for optional
    /// domain fields. Do not make this nullable.
    ///
    /// STOPGAP (remove this attribute once the real migration is applied):
    /// [NotMapped] until AddMustChangePasswordColumn migration exists and is
    /// applied — without it, EF Core's convention-based model builder auto-
    /// includes this property in every generated SELECT/INSERT against
    /// [security].[Users], which threw "Invalid column name 'MustChangePassword'"
    /// on EVERY login (OpenIddictEndpoints.cs), not just the new admin-setup
    /// flow, because the physical column didn't exist yet. [NotMapped] makes
    /// this a transient in-memory-only property (always false on load, any
    /// assignment doesn't persist) until the migration lands — safe, but the
    /// whole point of this flag does nothing until it's removed.
    /// </summary>
    [NotMapped]
    public bool MustChangePassword { get; private set; }

    // -- Navigation --
    // Read-only exposure; EF hydrates the backing list.
    private readonly List<UserRoleAssignment> _roleAssignments = [];
    public IReadOnlyList<UserRoleAssignment> RoleAssignments => _roleAssignments.AsReadOnly();

    private readonly List<UserDataAccessPolicy> _dataAccessPolicies = [];
    public IReadOnlyList<UserDataAccessPolicy> DataAccessPolicies => _dataAccessPolicies.AsReadOnly();

    // -- Factory --

    /// <summary>
    /// Creates a new user. The password is already hashed by the application layer.
    /// </summary>
    public static User Create(
        TenantId tenantId,
        string email,
        string fullName,
        HashedCredential passwordCredential,
        // NEW - optional trailing param, rule 5.24 pattern. Every existing
        // call site (CreateUserHandler, AdminUserSeeder) compiles unchanged
        // and continues to default to false.
        bool mustChangePassword = false)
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
            CreatedAt = DateTimeOffset.UtcNow,
            MustChangePassword = mustChangePassword
        };

        user.RaiseDomainEvent(new UserCreated(user.Id, tenantId, user.Email, user.FullName, user.CreatedAt));
        return user;
    }

    // -- Behaviour --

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
    /// Also clears MustChangePassword — a user who changes their own password
    /// (whether or not they were required to) has satisfied that requirement.
    /// </summary>
    public void ChangePassword(HashedCredential newCredential)
    {
        PasswordCredential = newCredential;
        MustChangePassword = false;
        RaiseDomainEvent(new UserPasswordChanged(Id, TenantId, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Administrative password reset — no current password required.
    /// Deliberately does NOT clear MustChangePassword — an admin resetting
    /// someone else's password doesn't mean that person has confirmed they
    /// know it; the reset flow itself decides whether to also flip the flag
    /// (e.g. TenantAdminSeeder always sets it true regardless of this method,
    /// since a temporary generated password always requires a follow-up
    /// change). If a future admin "reset and let them keep it" flow needs the
    /// opposite behavior, add an explicit overload rather than changing this
    /// one's default.
    /// </summary>
    public void ResetPassword(HashedCredential newCredential)
    {
        PasswordCredential = newCredential;
        RaiseDomainEvent(new UserPasswordReset(Id, TenantId, DateTimeOffset.UtcNow));
    }

    // -- Role Assignment --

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

    // -- Data Access Policy --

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