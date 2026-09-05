using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Commands;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.Exceptions;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace IESEnterprise.SecurityAndAccess.Application.Handlers;

// ── SHA256 password helper ────────────────────────────────────────────────────
// Single source of truth for password hashing in Phase 1 (ADR-006).
// Must match GetLoginContextQuery.GetLoginContextHandler and AdminUserSeeder exactly.
// NOT a public API — internal to the Handlers namespace.
internal static class PasswordHelper
{
    internal static string Hash(string plainText)
        => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(plainText)));

    /// <summary>
    /// Constant-time comparison to avoid timing-based attacks.
    /// </summary>
    internal static bool Verify(string plainText, string storedHash)
        => CryptographicOperations.FixedTimeEquals(
               Encoding.UTF8.GetBytes(Hash(plainText)),
               Encoding.UTF8.GetBytes(storedHash));
}

// ─── ISecurityQueryContext ────────────────────────────────────────────────────
public interface ISecurityQueryContext
{
    IQueryable<Domain.Aggregates.User> Users { get; }
    IQueryable<Domain.Aggregates.ApplicationRole> ApplicationRoles { get; }
    IQueryable<Domain.Aggregates.DataAccessPolicy> DataAccessPolicies { get; }
    IQueryable<UserRoleAssignment> UserRoleAssignments { get; }
    IQueryable<UserDataAccessPolicy> UserDataAccessPolicies { get; }
}

// =============================================================================
// QUERY HANDLERS
// =============================================================================

internal sealed class ListUsersQueryHandler(ISecurityQueryContext db)
    : IRequestHandler<ListUsersQuery, PagedResult<UserSummaryDto>>
{
    public async Task<PagedResult<UserSummaryDto>> Handle(
        ListUsersQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        var q = db.Users.Where(u => EF.Property<TenantId>(u, "TenantId") == tenantId);

        if (query.IsActiveFilter.HasValue)
            q = q.Where(u => u.IsActive == query.IsActiveFilter.Value);

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim().ToLower();
            q = q.Where(u => u.Email.Contains(term) || u.FullName.Contains(term));
        }

        var total = await q.CountAsync(ct);

        var items = await q
            .OrderBy(u => u.FullName)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(u => new UserSummaryDto(
                EF.Property<UserId>(u, "Id").Value,
                u.Email,
                u.FullName,
                u.IsActive,
                u.CreatedAt,
                u.RoleAssignments.Count(ra => ra.RevokedAt == null)))
            .ToListAsync(ct);

        return new PagedResult<UserSummaryDto>(items, total, query.Page, query.PageSize);
    }
}

internal sealed class GetUserDetailQueryHandler(ISecurityQueryContext db)
    : IRequestHandler<GetUserDetailQuery, UserDetailDto?>
{
    public async Task<UserDetailDto?> Handle(
        GetUserDetailQuery query, CancellationToken ct)
    {
        var userId = new UserId(query.UserId);
        var tenantId = new TenantId(query.TenantId);

        var combinedData = await db.Users
            .Where(u => EF.Property<UserId>(u, "Id") == userId
                     && EF.Property<TenantId>(u, "TenantId") == tenantId)
            .Select(u => new
            {
                User = new
                {
                    Id = EF.Property<UserId>(u, "Id").Value,
                    TenantId = EF.Property<TenantId>(u, "TenantId").Value,
                    u.Email,
                    u.FullName,
                    u.IsActive,
                    u.CreatedAt
                },
                RoleAssignments = db.UserRoleAssignments
                    .Where(ra => EF.Property<UserId>(ra, "UserId") == userId
                              && EF.Property<TenantId>(ra, "TenantId") == tenantId)
                    .Select(ra => new
                    {
                        ra.Id,
                        RoleId = EF.Property<ApplicationRoleId>(ra, "RoleId"),
                        ra.AssignedAt,
                        ra.RevokedAt,
                        ra.RevokedBy
                    })
                    .ToList(),
                DataAccessPolicies = db.UserDataAccessPolicies
                    .Where(udap => EF.Property<UserId>(udap, "UserId") == userId
                                && EF.Property<TenantId>(udap, "TenantId") == tenantId)
                    .Select(udap => new
                    {
                        PolicyId = EF.Property<DataAccessPolicyId>(udap, "DataAccessPolicyId"),
                        udap.AssignedAt
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(ct);

        if (combinedData is null) return null;

        var allRoles = await db.ApplicationRoles
            .Where(r => EF.Property<TenantId>(r, "TenantId") == tenantId)
            .ToListAsync(ct);
        var roleMap = allRoles.ToDictionary(r => r.Id.Value, r => r);

        var typedPolicyIds = combinedData.DataAccessPolicies.Select(p => p.PolicyId).ToList();
        var policies = await db.DataAccessPolicies
            .Where(p => typedPolicyIds.Contains(EF.Property<DataAccessPolicyId>(p, "Id"))
                     && EF.Property<TenantId>(p, "TenantId") == tenantId)
            .Select(p => new {
                Id = EF.Property<DataAccessPolicyId>(p, "Id").Value,
                p.Name,
                p.AllowedBusinessUnitIds,
                p.AllowedLegalEntityIds
            })
            .ToListAsync(ct);
        var policyMap = policies.ToDictionary(p => p.Id, p => p);

        var roleAssignmentDtos = combinedData.RoleAssignments.Select(ra =>
        {
            roleMap.TryGetValue(ra.RoleId.Value, out var role);
            return new UserRoleAssignmentDto(
                ra.Id.Value,
                ra.RoleId.Value,
                role?.Name ?? "Unknown",
                role?.ContextName ?? string.Empty,
                ra.AssignedAt,
                ra.RevokedAt,
                ra.RevokedBy?.Value);
        }).ToList();

        var policyDtos = combinedData.DataAccessPolicies.Select(udap =>
        {
            policyMap.TryGetValue(udap.PolicyId.Value, out var policy);
            return new UserDataAccessPolicyDto(
                udap.PolicyId.Value,
                policy?.Name ?? "Unknown",
                policy?.AllowedBusinessUnitIds.Ids.ToList() ?? new List<Guid>(),
                udap.AssignedAt);
        }).ToList();

        return new UserDetailDto(
            combinedData.User.Id,
            combinedData.User.TenantId,
            combinedData.User.Email,
            combinedData.User.FullName,
            combinedData.User.IsActive,
            combinedData.User.CreatedAt,
            roleAssignmentDtos,
            policyDtos);
    }
}

internal sealed class ListApplicationRolesQueryHandler(IApplicationRoleRepository roleRepository)
    : IRequestHandler<ListApplicationRolesQuery, IReadOnlyList<ApplicationRoleDto>>
{
    public async Task<IReadOnlyList<ApplicationRoleDto>> Handle(
        ListApplicationRolesQuery query, CancellationToken ct)
    {
        var roles = await roleRepository.ListByTenantAsync(new TenantId(query.TenantId), ct);
        return roles.Select(r => new ApplicationRoleDto(
            r.Id.Value, r.Name, r.Description, r.ContextName,
            r.IsSystemRole, r.Permissions.Permissions.ToList()))
            .ToList();
    }
}

public class ListDataAccessPoliciesQueryHandler : IRequestHandler<ListDataAccessPoliciesQuery, IReadOnlyList<DataAccessPolicyDto>>
{
    private readonly IDataAccessPolicyRepository _repository;
    private readonly ICurrentUser _currentUser;

    public ListDataAccessPoliciesQueryHandler(IDataAccessPolicyRepository repository, ICurrentUser currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<DataAccessPolicyDto>> Handle(ListDataAccessPoliciesQuery query, CancellationToken ct)
    {
        // 1. Fetch from DB (EF will now ignore the dummy BusinessUnitId column)
        var policies = await _repository.ListByTenantAsync(new TenantId(query.TenantId), ct);

        // 2. Get the REAL BusinessUnitId from the global context
        var activeBusinessUnitId = _currentUser.BusinessUnitId;

        // 3. Map to DTO, injecting the context value
        return policies.Select(p => new DataAccessPolicyDto(
            p.Id.Value,
            p.Name,
            p.ContextName?.ToString() ?? string.Empty,
            p.AllowedBusinessUnitIds.Ids.ToList(),
            p.AllowedLegalEntityIds.Ids.ToList()
        )).ToList();
    }
}

internal sealed class GetDataAccessPolicyQueryHandler(IDataAccessPolicyRepository policyRepository)
    : IRequestHandler<GetDataAccessPolicyQuery, DataAccessPolicyDto?>
{
    public async Task<DataAccessPolicyDto?> Handle(
        GetDataAccessPolicyQuery query, CancellationToken ct)
    {
        var policy = await policyRepository.FindByIdAsync(
            new DataAccessPolicyId(query.PolicyId), new TenantId(query.TenantId), ct);

        if (policy is null) return null;

        return new DataAccessPolicyDto(
            policy.Id.Value,
            policy.Name,
            policy.ContextName?.ToString() ?? string.Empty,
            policy.AllowedBusinessUnitIds.Ids.ToList(),
            policy.AllowedLegalEntityIds.Ids.ToList());
    }
}

// =============================================================================
// COMMAND HANDLERS
// =============================================================================

internal sealed class CreateUserHandler(IUserRepository userRepo)
    : IRequestHandler<CreateUserCommand, Guid>
{
    public async Task<Guid> Handle(CreateUserCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);

        // SHA256 — must match GetLoginContextQuery and AdminUserSeeder (ADR-006)
        var hash = PasswordHelper.Hash(cmd.Password);
        var credential = HashedCredential.From(hash, PasswordHashAlgorithm.Sha256);

        var user = User.Create(tenantId, cmd.Email, cmd.FullName, credential);
        Console.WriteLine($"[DEBUG-1] CreateUserHandler: User.Create() done, DomainEvents count = {user.DomainEvents.Count}");
        await userRepo.AddAsync(user, ct);
        Console.WriteLine($"[DEBUG-1] CreateUserHandler: AddAsync() returned successfully");
        return user.Id.Value;
    }
}

internal sealed class UpdateUserFullNameHandler(IUserRepository userRepo)
    : IRequestHandler<UpdateUserFullNameCommand, Unit>
{
    public async Task<Unit> Handle(UpdateUserFullNameCommand cmd, CancellationToken ct)
    {
        var user = await userRepo.FindByIdAsync(
            new UserId(cmd.UserId), new TenantId(cmd.TenantId), ct)
            ?? throw new InvalidOperationException($"User {cmd.UserId} not found.");

        user.UpdateFullName(cmd.NewFullName);
        await userRepo.UpdateAsync(user, ct);
        return Unit.Value;
    }
}

internal sealed class DeactivateUserHandler(IUserRepository userRepo)
    : IRequestHandler<DeactivateUserCommand, Unit>
{
    public async Task<Unit> Handle(DeactivateUserCommand cmd, CancellationToken ct)
    {
        if (cmd.UserId == cmd.RequestingUserId)
            throw new InvalidOperationException("A user cannot deactivate their own account.");

        var user = await userRepo.FindByIdAsync(
            new UserId(cmd.UserId), new TenantId(cmd.TenantId), ct)
            ?? throw new InvalidOperationException($"User {cmd.UserId} not found.");

        user.Deactivate();
        await userRepo.UpdateAsync(user, ct);
        return Unit.Value;
    }
}

internal sealed class ReactivateUserHandler(IUserRepository userRepo)
    : IRequestHandler<ReactivateUserCommand, Unit>
{
    public async Task<Unit> Handle(ReactivateUserCommand cmd, CancellationToken ct)
    {
        var user = await userRepo.FindByIdAsync(
            new UserId(cmd.UserId), new TenantId(cmd.TenantId), ct)
            ?? throw new InvalidOperationException($"User {cmd.UserId} not found.");

        user.Reactivate();
        await userRepo.UpdateAsync(user, ct);
        return Unit.Value;
    }
}

internal sealed class ResetUserPasswordHandler(IUserRepository userRepo)
    : IRequestHandler<ResetUserPasswordCommand, Unit>
{
    public async Task<Unit> Handle(ResetUserPasswordCommand cmd, CancellationToken ct)
    {
        var user = await userRepo.FindByIdAsync(
            new UserId(cmd.UserId), new TenantId(cmd.TenantId), ct)
            ?? throw new InvalidOperationException($"User {cmd.UserId} not found.");

        // SHA256 — must match GetLoginContextQuery and AdminUserSeeder (ADR-006)
        var hash = PasswordHelper.Hash(cmd.NewPassword);
        var credential = HashedCredential.From(hash, PasswordHashAlgorithm.Sha256);

        user.ResetPassword(credential);
        await userRepo.UpdateAsync(user, ct);
        return Unit.Value;
    }
}

internal sealed class ChangeUserPasswordHandler(IUserRepository userRepo)
    : IRequestHandler<ChangeUserPasswordCommand, Unit>
{
    public async Task<Unit> Handle(ChangeUserPasswordCommand cmd, CancellationToken ct)
    {
        var user = await userRepo.FindByIdAsync(
            new UserId(cmd.UserId), new TenantId(cmd.TenantId), ct)
            ?? throw new InvalidOperationException($"User {cmd.UserId} not found.");

        // Verify current password against stored SHA256 hash (ADR-006)
        if (!PasswordHelper.Verify(cmd.CurrentPassword, user.PasswordCredential.Hash))
            throw new InvalidOperationException("Current password is incorrect.");

        var hash = PasswordHelper.Hash(cmd.NewPassword);
        var credential = HashedCredential.From(hash, PasswordHashAlgorithm.Sha256);

        user.ChangePassword(credential);
        await userRepo.UpdateAsync(user, ct);
        return Unit.Value;
    }
}

internal sealed class AssignRoleToUserHandler(
    IUserRepository userRepo,
    IApplicationRoleRepository roleRepo)
    : IRequestHandler<AssignRoleToUserCommand, Guid>
{
    public async Task<Guid> Handle(AssignRoleToUserCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var roleId = new ApplicationRoleId(cmd.RoleId);

        _ = await roleRepo.FindByIdAsync(roleId, tenantId, ct)
            ?? throw new InvalidOperationException($"Role {cmd.RoleId} not found.");

        var user = await userRepo.FindByIdWithAssignmentsAsync(
            new UserId(cmd.UserId), tenantId, ct)
            ?? throw new InvalidOperationException($"User {cmd.UserId} not found.");

        var assignment = user.AssignRole(roleId);

        await userRepo.UpdateAsync(user, ct);
        return assignment.Id.Value;
    }
}

internal sealed class RevokeRoleFromUserHandler(IUserRepository userRepo)
    : IRequestHandler<RevokeRoleFromUserCommand, Unit>
{
    public async Task<Unit> Handle(RevokeRoleFromUserCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var roleId = new ApplicationRoleId(cmd.RoleId);

        var user = await userRepo.FindByIdWithAssignmentsAsync(
            new UserId(cmd.UserId), tenantId, ct)
            ?? throw new InvalidOperationException($"User {cmd.UserId} not found.");

        user.RevokeRole(roleId, new UserId(cmd.RequestingUserId));

        await userRepo.UpdateAsync(user, ct);
        return Unit.Value;
    }
}

// ── SetUserThemePreferenceHandler ─────────────────────────────────────────────
// Self-service ONLY — a user sets their own theme. Deliberately NOT gated by an
// elevated [Permission]; role-based commands elsewhere in this file are admins
// acting on OTHER users (AssignRoleToUserHandler, ResetUserPasswordHandler),
// which is a different shape of operation. The self-check below mirrors the
// existing self-referential guard pattern already used in DeactivateUserHandler.
//
// Notably: this handler does NOT touch IUserRepository or the User aggregate
// at all. Theme preference is not domain state — see IUserPreferencesStore's
// doc comment. There is no aggregate to load, no invariant to enforce beyond
// the theme whitelist below, and no domain event to raise.
internal sealed class SetUserThemePreferenceHandler(IUserPreferencesStore preferencesStore)
    : IRequestHandler<SetUserThemePreferenceCommand, Unit>
{
    // Free Radzen Blazor themes only — all 10, confirmed against Radzen's
    // official GitHub README (github.com/radzenhq/radzen-blazor) and live
    // theme-service demo (blazor.radzen.com/theme-service): 5 light + their
    // dark variants. Note "Default"'s dark variant is officially just named
    // "Dark", not "Default Dark" — that's not a typo below.
    // Material 3 (+ Dark/Expressive) and Fluent (+ Dark) are Pro-only — do not
    // add them here without confirming an active Radzen Blazor Pro license.
    //
    // BUG FIX: this whitelist previously only had the 5 light entries, so any
    // dark theme selected in ThemeSwitcher.razor threw here (500), silently
    // swallowed by that component's best-effort catch block — the theme
    // applied visually for the session but never persisted, reverting to
    // "material" on every subsequent login.
    internal static readonly HashSet<string> AllowedThemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "clarionsphere",
        "material",   "material-dark",
        "standard",   "standard-dark",
        "default",    "dark",
        "humanistic", "humanistic-dark",
        "software",   "software-dark"
    };

    public async Task<Unit> Handle(SetUserThemePreferenceCommand cmd, CancellationToken ct)
    {
        if (cmd.UserId != cmd.RequestingUserId)
            throw new InvalidOperationException("Users may only change their own theme preference.");

        if (cmd.Theme is not null && !AllowedThemes.Contains(cmd.Theme))
            throw new InvalidOperationException(
                $"'{cmd.Theme}' is not a supported theme. Allowed: {string.Join(", ", AllowedThemes)}.");

        await preferencesStore.SetThemeAsync(cmd.UserId, cmd.TenantId, cmd.Theme, ct);
        return Unit.Value;
    }
}

internal sealed class CreateApplicationRoleHandler(IApplicationRoleRepository roleRepo)
    : IRequestHandler<CreateApplicationRoleCommand, Guid>
{
    public async Task<Guid> Handle(CreateApplicationRoleCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);

        var existing = await roleRepo.FindByNameAsync(cmd.Name, tenantId, ct);
        if (existing is not null)
            throw new InvalidOperationException($"A role named '{cmd.Name}' already exists in this tenant.");

        var role = ApplicationRole.Create(
            tenantId, cmd.Name, cmd.Description,
            cmd.ContextName, cmd.IsSystemRole, cmd.Permissions);

        await roleRepo.AddAsync(role, ct);
        return role.Id.Value;
    }
}

internal sealed class DeleteApplicationRoleHandler(IApplicationRoleRepository roleRepo)
    : IRequestHandler<DeleteApplicationRoleCommand, Unit>
{
    public async Task<Unit> Handle(DeleteApplicationRoleCommand cmd, CancellationToken ct)
    {
        var role = await roleRepo.FindByIdAsync(
            new ApplicationRoleId(cmd.RoleId), new TenantId(cmd.TenantId), ct)
            ?? throw new InvalidOperationException($"Role {cmd.RoleId} not found.");

        if (role.IsSystemRole)
            throw new InvalidOperationException("System roles cannot be deleted.");

        await roleRepo.DeleteAsync(role, ct);
        return Unit.Value;
    }
}

internal sealed class CreateDataAccessPolicyHandler(IDataAccessPolicyRepository policyRepo)
    : IRequestHandler<CreateDataAccessPolicyCommand, Guid>
{
    public async Task<Guid> Handle(CreateDataAccessPolicyCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);

        // Pass the lists directly to the domain Create method
        var policy = DataAccessPolicy.Create(
            tenantId,
            cmd.Name,
            cmd.ContextName,
            cmd.AllowedBusinessUnitIds,
            cmd.AllowedLegalEntityIds);

        await policyRepo.AddAsync(policy, ct);
        return policy.Id.Value;
    }
}

internal sealed class UpdateDataAccessPolicyHandler(IDataAccessPolicyRepository policyRepo)
    : IRequestHandler<UpdateDataAccessPolicyCommand, Unit>
{
    public async Task<Unit> Handle(UpdateDataAccessPolicyCommand cmd, CancellationToken ct)
    {
        var policy = await policyRepo.FindByIdAsync(
            new DataAccessPolicyId(cmd.PolicyId), new TenantId(cmd.TenantId), ct)
            ?? throw new InvalidOperationException($"Policy {cmd.PolicyId} not found.");

        // Pass the lists directly to the domain Update method
        policy.Update(
            cmd.Name,
            cmd.ContextName,
            cmd.AllowedBusinessUnitIds,
            cmd.AllowedLegalEntityIds);

        await policyRepo.UpdateAsync(policy, ct);
        return Unit.Value;
    }
}

internal sealed class AssignDataAccessPolicyToUserHandler(
    IUserRepository userRepo,
    IDataAccessPolicyRepository policyRepo)
    : IRequestHandler<AssignDataAccessPolicyToUserCommand, Unit>
{
    public async Task<Unit> Handle(AssignDataAccessPolicyToUserCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var policyId = new DataAccessPolicyId(cmd.PolicyId);

        _ = await policyRepo.FindByIdAsync(policyId, tenantId, ct)
            ?? throw new InvalidOperationException($"Policy {cmd.PolicyId} not found.");

        var user = await userRepo.FindByIdWithAssignmentsAsync(
            new UserId(cmd.UserId), tenantId, ct)
            ?? throw new InvalidOperationException($"User {cmd.UserId} not found.");

        user.AssignDataAccessPolicy(policyId);
        await userRepo.UpdateAsync(user, ct);
        return Unit.Value;
    }
}

internal sealed class RevokeDataAccessPolicyFromUserHandler(IUserRepository userRepo)
    : IRequestHandler<RevokeDataAccessPolicyFromUserCommand, Unit>
{
    public async Task<Unit> Handle(RevokeDataAccessPolicyFromUserCommand cmd, CancellationToken ct)
    {
        var user = await userRepo.FindByIdWithAssignmentsAsync(
            new UserId(cmd.UserId), new TenantId(cmd.TenantId), ct)
            ?? throw new InvalidOperationException($"User {cmd.UserId} not found.");

        user.RevokeDataAccessPolicy(new DataAccessPolicyId(cmd.PolicyId));
        await userRepo.UpdateAsync(user, ct);
        return Unit.Value;
    }
}

internal sealed class ListUsersByRoleNameQueryHandler(
    IUserRepository userRepository, IApplicationRoleRepository roleRepository)
    : IQueryHandler<ListUsersByRoleNameQuery, IReadOnlyList<AssignableUserDto>>
{
    public async Task<IReadOnlyList<AssignableUserDto>> Handle(
        ListUsersByRoleNameQuery q, CancellationToken ct)
    {
        var tenantId = new TenantId(q.TenantId);
        var role = await roleRepository.FindByNameAsync(q.RoleName, tenantId, ct);
        if (role is null) return [];

        var users = await userRepository.GetActiveByRoleIdAsync(role.Id, tenantId, ct);
        return users
            .Select(u => new AssignableUserDto(u.Id.Value, u.FullName, u.Email))
            .OrderBy(u => u.FullName)
            .ToList();
    }
}