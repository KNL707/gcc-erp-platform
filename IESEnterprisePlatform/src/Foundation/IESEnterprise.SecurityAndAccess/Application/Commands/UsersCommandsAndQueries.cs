//using IESEnterprise.Platform.SharedKernel.Application.Contracts;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace IESEnterprise.SecurityAndAccess.Application.Commands;

// ═══════════════════════════════════════════════════════════════════════════════
// USER COMMANDS
// ═══════════════════════════════════════════════════════════════════════════════

[Permission("User:Create")]
public sealed record CreateUserCommand(
    Guid TenantId,
    string Email,
    string FullName,
    string Password) : ICommand<Guid>;

[Permission("User:Update")]
public sealed record UpdateUserFullNameCommand(
    Guid TenantId,
    Guid UserId,
    string NewFullName) : ICommand<Unit>;

[Permission("User:Update")]
public sealed record ChangeUserPasswordCommand(
    Guid TenantId,
    Guid UserId,
    string CurrentPassword,
    string NewPassword) : ICommand<Unit>;

[Permission("User:ResetPassword")]
public sealed record ResetUserPasswordCommand(
    Guid TenantId,
    Guid UserId,
    string NewPassword) : ICommand<Unit>;

[Permission("User:Deactivate")]
public sealed record DeactivateUserCommand(
    Guid TenantId,
    Guid UserId,
    Guid RequestingUserId) : ICommand<Unit>;

[Permission("User:Reactivate")]
public sealed record ReactivateUserCommand(
    Guid TenantId,
    Guid UserId) : ICommand<Unit>;

[Permission("User:Read")]
public sealed record ListUsersByRoleNameQuery(Guid TenantId, string RoleName)
    : IQuery<IReadOnlyList<AssignableUserDto>>;

public sealed record AssignableUserDto(Guid UserId, string FullName, string Email);

/// <summary>
/// Self-service: a user sets their own theme preference. RequestingUserId must
/// equal UserId — enforced in SetUserThemePreferenceHandler. Theme may be null
/// to clear the preference and revert to the application default.
/// </summary>
[Permission("Security:ManageOwnPreferences")]
public sealed record SetUserThemePreferenceCommand(
    Guid TenantId,
    Guid UserId,
    Guid RequestingUserId,
    string? Theme) : ICommand;

// ══════════════════════════════════════════════════════════════════════════════
// ROLE ASSIGNMENT COMMANDS
// ═══════════════════════════════════════════════════════════════════════════════

[Permission("ApplicationRole:Assign")]
public sealed record AssignRoleToUserCommand(
    Guid TenantId,
    Guid UserId,
    Guid RoleId) : ICommand<Guid>;

[Permission("ApplicationRole:Assign")]
public sealed record RevokeRoleFromUserCommand(
    Guid TenantId,
    Guid UserId,
    Guid RoleId,
    Guid RequestingUserId) : ICommand<Unit>;

// ═══════════════════════════════════════════════════════════════════════════════
// DATA ACCESS POLICY COMMANDS
// ═══════════════════════════════════════════════════════════════════════════════

[Permission("DataAccessPolicy:Create")]
public sealed record CreateDataAccessPolicyCommand(
    Guid TenantId,
    string Name,
    string ContextName,
    List<Guid> AllowedBusinessUnitIds, // Changed from Guid BusinessUnitId
    List<Guid> AllowedLegalEntityIds) : ICommand<Guid>;

[Permission("DataAccessPolicy:Update")]
public sealed record UpdateDataAccessPolicyCommand(
    Guid TenantId,
    Guid PolicyId,
    string Name,
    string ContextName,
    List<Guid> AllowedBusinessUnitIds, // Changed from Guid BusinessUnitId
    List<Guid> AllowedLegalEntityIds) : ICommand<Unit>;

[Permission("DataAccessPolicy:Assign")]
public sealed record AssignDataAccessPolicyToUserCommand(
    Guid TenantId,
    Guid UserId,
    Guid PolicyId) : ICommand<Unit>;

[Permission("DataAccessPolicy:Assign")]
public sealed record RevokeDataAccessPolicyFromUserCommand(
    Guid TenantId,
    Guid UserId,
    Guid PolicyId) : ICommand<Unit>;

// ═══════════════════════════════════════════════════════════════════════════════
// APPLICATION ROLE COMMANDS
// ═══════════════════════════════════════════════════════════════════════════════

[Permission("ApplicationRole:Create")]
public sealed record CreateApplicationRoleCommand(
    Guid TenantId,
    string Name,
    string Description,
    string ContextName,
    bool IsSystemRole,
    IEnumerable<string> Permissions) : ICommand<Guid>;

[Permission("ApplicationRole:Delete")]
public sealed record DeleteApplicationRoleCommand(
    Guid TenantId,
    Guid RoleId) : ICommand<Unit>;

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
public sealed record ListApplicationRolesQuery(Guid TenantId)
    : IQuery<IReadOnlyList<ApplicationRoleDto>>;

[Permission("DataAccessPolicy:Read")]
public sealed record ListDataAccessPoliciesQuery(Guid TenantId)
    : IQuery<IReadOnlyList<DataAccessPolicyDto>>;

[Permission("DataAccessPolicy:Read")]
public sealed record GetDataAccessPolicyQuery(
    Guid TenantId,
    Guid PolicyId) : IQuery<DataAccessPolicyDto?>;

// ═══════════════════════════════════════════════════════════════════════════════
// DTOS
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
    DateTimeOffset AssignedAt,
    DateTimeOffset? RevokedAt,
    Guid? RevokedBy);

// v8 — Mirrors DataAccessPolicyDto: single BU replaced with list.
// GetUserDetailQueryHandler passes AllowedBusinessUnitIds.Select(b => b.Value).ToList()
// into this position — must be IReadOnlyList<Guid>, not Guid.
public sealed record UserDataAccessPolicyDto(
    Guid DataAccessPolicyId,
    string PolicyName,
    IReadOnlyList<Guid> AllowedBusinessUnitIds,
    DateTimeOffset AssignedAt);

public sealed record ApplicationRoleDto(
    Guid RoleId,
    string Name,
    string Description,
    string ContextName,
    bool IsSystemRole,
    IReadOnlyList<string> Permissions);

// v8 — Domain now carries multi-BU / multi-LE lists.
// BusinessUnitId (single Guid) removed; AllowedBusinessUnitIds list added to match
// DataAccessPolicy aggregate and CreateDataAccessPolicyCommand parameter shapes.
public sealed record DataAccessPolicyDto(
    Guid PolicyId,
    string Name,
    string ContextName,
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