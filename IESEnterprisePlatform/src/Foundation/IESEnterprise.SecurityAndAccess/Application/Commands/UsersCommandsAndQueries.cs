using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.SecurityAndAccess.Application.Commands;

// ═══════════════════════════════════════════════════════════════════════════════
// USER COMMANDS
// ═══════════════════════════════════════════════════════════════════════════════

/// <summary>Creates a new user within the tenant. Password will be hashed by the handler.</summary>
[Permission("User:Create")]
public sealed record CreateUserCommand(
    Guid TenantId,
    string Email,
    string FullName,
    string Password,
    Guid? InitialRoleId = null) : ICommand<Guid>;

/// <summary>Updates the user's full name.</summary>
[Permission("User:Update")]
public sealed record UpdateUserFullNameCommand(
    Guid TenantId,
    Guid UserId,
    string NewFullName) : ICommand;

/// <summary>Changes password — requires the current password for verification.</summary>
[Permission("User:Update")]
public sealed record ChangeUserPasswordCommand(
    Guid TenantId,
    Guid UserId,
    string CurrentPassword,
    string NewPassword) : ICommand;

/// <summary>Admin resets a user's password without requiring the current password.</summary>
[Permission("User:ResetPassword")]
public sealed record ResetUserPasswordCommand(
    Guid TenantId,
    Guid UserId,
    string NewPassword) : ICommand;

/// <summary>Deactivates a user — they can no longer log in.</summary>
[Permission("User:Deactivate")]
public sealed record DeactivateUserCommand(
    Guid TenantId,
    Guid UserId,
    Guid RequestingUserId) : ICommand;

/// <summary>Reactivates a previously deactivated user.</summary>
[Permission("User:Reactivate")]
public sealed record ReactivateUserCommand(
    Guid TenantId,
    Guid UserId) : ICommand;

// ═══════════════════════════════════════════════════════════════════════════════
// ROLE ASSIGNMENT COMMANDS
// ═══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Assigns an ApplicationRole to a user, scoped to a specific BusinessUnit (ADR-007).
/// BusinessUnitId is required — roles are always BU-scoped.
/// </summary>
[Permission("ApplicationRole:Assign")]
public sealed record AssignRoleToUserCommand(
    Guid TenantId,
    Guid UserId,
    Guid RoleId,
    Guid BusinessUnitId) : ICommand<Guid>;

/// <summary>
/// Revokes a role assignment identified by the natural key (UserId, RoleId, BusinessUnitId).
/// UserRoleAssignmentId is ephemeral — the shadow __EFId int is the actual DB PK and is
/// not exposed. The unique index on (UserId, RoleId, BusinessUnitId) is the correct identity.
/// </summary>
[Permission("ApplicationRole:Assign")]
public sealed record RevokeRoleFromUserCommand(
    Guid TenantId,
    Guid UserId,
    Guid RoleId,
    Guid BusinessUnitId) : ICommand;

// ═══════════════════════════════════════════════════════════════════════════════
// DATA ACCESS POLICY COMMANDS
// ═══════════════════════════════════════════════════════════════════════════════

/// <summary>Creates a new DataAccessPolicy defining which BUs/LegalEntities are visible.</summary>
[Permission("DataAccessPolicy:Create")]
public sealed record CreateDataAccessPolicyCommand(
    Guid TenantId,
    string Name,
    List<Guid> AllowedBusinessUnitIds,
    List<Guid> AllowedLegalEntityIds) : ICommand<Guid>;

/// <summary>Updates an existing DataAccessPolicy's name and allowed scope.</summary>
[Permission("DataAccessPolicy:Update")]
public sealed record UpdateDataAccessPolicyCommand(
    Guid TenantId,
    Guid PolicyId,
    string Name,
    List<Guid> AllowedBusinessUnitIds,
    List<Guid> AllowedLegalEntityIds) : ICommand;

/// <summary>Assigns a DataAccessPolicy to a user.</summary>
[Permission("DataAccessPolicy:Assign")]
public sealed record AssignDataAccessPolicyToUserCommand(
    Guid TenantId,
    Guid UserId,
    Guid PolicyId) : ICommand;

/// <summary>Revokes a DataAccessPolicy from a user.</summary>
[Permission("DataAccessPolicy:Assign")]
public sealed record RevokeDataAccessPolicyFromUserCommand(
    Guid TenantId,
    Guid UserId,
    Guid PolicyId) : ICommand;

// ═══════════════════════════════════════════════════════════════════════════════
// APPLICATION ROLE COMMANDS
// ═══════════════════════════════════════════════════════════════════════════════

/// <summary>Creates a new ApplicationRole for the tenant.</summary>
[Permission("ApplicationRole:Create")]
public sealed record CreateApplicationRoleCommand(
    Guid TenantId,
    string Name,
    string Description,
    string ContextName,
    bool IsSystemRole,
    IEnumerable<string> Permissions) : ICommand<Guid>;

/// <summary>Deletes a custom (non-system) ApplicationRole.</summary>
[Permission("ApplicationRole:Delete")]
public sealed record DeleteApplicationRoleCommand(
    Guid TenantId,
    Guid RoleId) : ICommand;

// ═══════════════════════════════════════════════════════════════════════════════
// QUERIES
// ═══════════════════════════════════════════════════════════════════════════════

[Permission("User:Read")]
public sealed record ListUsersQuery(
    Guid TenantId,
    bool? IsActiveFilter = null,
    string? SearchTerm = null,
    int Page = 1,
    int PageSize = 25) : IQuery<PagedResult<UserSummaryDto>>;

[Permission("User:Read")]
public sealed record GetUserDetailQuery(
    Guid TenantId,
    Guid UserId) : IQuery<UserDetailDto?>;

[Permission("ApplicationRole:Read")]
public sealed record ListApplicationRolesQuery(
    Guid TenantId) : IQuery<IReadOnlyList<ApplicationRoleDto>>;

[Permission("DataAccessPolicy:Read")]
public sealed record ListDataAccessPoliciesQuery(
    Guid TenantId) : IQuery<IReadOnlyList<DataAccessPolicyDto>>;

[Permission("DataAccessPolicy:Read")]
public sealed record GetDataAccessPolicyQuery(
    Guid TenantId,
    Guid PolicyId) : IQuery<DataAccessPolicyDto?>;

// ═══════════════════════════════════════════════════════════════════════════════
// DTOs
// ═══════════════════════════════════════════════════════════════════════════════

public sealed record UserSummaryDto(
    Guid UserId,
    string Email,
    string FullName,
    bool IsActive,
    DateTimeOffset CreatedAt,
    int RoleCount);

public sealed record UserDetailDto(
    Guid UserId,
    Guid TenantId,
    string Email,
    string FullName,
    bool IsActive,
    DateTimeOffset CreatedAt,
    IReadOnlyList<UserRoleAssignmentDto> RoleAssignments,
    IReadOnlyList<UserDataAccessPolicyDto> DataAccessPolicies);

public sealed record UserRoleAssignmentDto(
    Guid AssignmentId,
    Guid RoleId,
    string RoleName,
    string ContextName,
    Guid BusinessUnitId,
    DateTimeOffset AssignedAt);

public sealed record UserDataAccessPolicyDto(
    Guid PolicyId,
    string PolicyName,
    DateTimeOffset AssignedAt);

public sealed record ApplicationRoleDto(
    Guid RoleId,
    string Name,
    string Description,
    string ContextName,
    bool IsSystemRole,
    IReadOnlyList<string> Permissions);

public sealed record DataAccessPolicyDto(
    Guid PolicyId,
    string Name,
    IReadOnlyList<Guid> AllowedBusinessUnitIds,
    IReadOnlyList<Guid> AllowedLegalEntityIds);

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize)
{
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasNextPage => Page < TotalPages;
    public bool HasPreviousPage => Page > 1;
}