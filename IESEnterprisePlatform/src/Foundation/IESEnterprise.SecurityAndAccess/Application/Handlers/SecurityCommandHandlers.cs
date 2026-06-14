using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Commands;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.Exceptions;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SecurityAndAccess.Application.Handlers;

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

// ─── ListUsersQueryHandler ────────────────────────────────────────────────────

internal sealed class ListUsersQueryHandler(ISecurityQueryContext db)
    : IRequestHandler<ListUsersQuery, PagedResult<UserSummaryDto>>
{
    public async Task<PagedResult<UserSummaryDto>> Handle(
        ListUsersQuery query, CancellationToken ct)
    {
        // 1. Keep the strongly-typed TenantId from the query object
        //var tenantId = query.TenantId;
        var tenantId = new TenantId(query.TenantId);

        // 2. Change <Guid> to <TenantId> to match the EF Core ValueConverter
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
                // 3. Change <Guid> to your strongly-typed ID type (e.g., UserId).
                //    If your DTO requires a raw Guid, append .Value (EF Core can translate this in projections).
                EF.Property<UserId>(u, "Id").Value,
                u.Email,
                u.FullName,
                u.IsActive,
                u.CreatedAt,
                u.RoleAssignments.Count))
            .ToListAsync(ct);

        return new PagedResult<UserSummaryDto>(items, total, query.Page, query.PageSize);
    }
}


// ─── GetUserDetailQueryHandler ────────────────────────────────────────────────

internal sealed class GetUserDetailQueryHandler(
    ISecurityQueryContext db,
    IApplicationRoleRepository roleRepository)
    : IRequestHandler<GetUserDetailQuery, UserDetailDto?>
{
    public async Task<UserDetailDto?> Handle(
    //GetUserDetailQuery query, CancellationToken ct)
    //{
    //    var rawUserId = query.UserId;
    //    var rawTenantId = query.TenantId;

    //    // Project directly — never materialize User entity.
    //    // EF identity resolution on FirstOrDefaultAsync triggers Sanitize on UserId VO.
    //    // Projection bypasses that path entirely.
    //    var userData = await db.Users
    //        .Where(u => EF.Property<Guid>(u, "Id") == rawUserId
    //                 && EF.Property<Guid>(u, "TenantId") == rawTenantId)
    //        .Select(u => new
    //        {
    //            Id = EF.Property<Guid>(u, "Id"),       // rule 5.22
    //            TenantId = EF.Property<Guid>(u, "TenantId"), // rule 5.22
    //            u.Email,
    //            u.FullName,
    //            u.IsActive,
    //            u.CreatedAt
    //        })
    //        .FirstOrDefaultAsync(ct);

    //    if (userData is null) return null;

    //    var roleAssignments = await db.UserRoleAssignments
    //        .Where(ra => EF.Property<Guid>(ra, "UserId") == rawUserId
    //                  && EF.Property<Guid>(ra, "TenantId") == rawTenantId)
    //        .Select(ra => new
    //        {
    //            RoleId = EF.Property<Guid>(ra, "RoleId"), // rule 5.22
    //            ra.BusinessUnitId,
    //            ra.AssignedAt
    //        })
    //        .ToListAsync(ct);

    //    var dataAccessPolicies = await db.UserDataAccessPolicies
    //        .Where(udap => EF.Property<Guid>(udap, "UserId") == rawUserId
    //                    && EF.Property<Guid>(udap, "TenantId") == rawTenantId)
    //        .Select(udap => new
    //        {
    //            PolicyId = EF.Property<Guid>(udap, "PolicyId"), // rule 5.22
    //            udap.AssignedAt
    //        })
    //        .ToListAsync(ct);

    //    var tenantId = new TenantId(rawTenantId);
    //    var allRoles = await roleRepository.ListByTenantAsync(tenantId, ct);
    //    var roleMap = allRoles.ToDictionary(r => r.Id.Value, r => r);

    //    var roleAssignmentDtos = roleAssignments.Select(ra =>
    //    {
    //        roleMap.TryGetValue(ra.RoleId, out var role);
    //        return new UserRoleAssignmentDto(
    //            Guid.NewGuid(),   // assignment has no stable Guid — shadow __EFId
    //            ra.RoleId,
    //            role?.Name ?? "Unknown",
    //            role?.ContextName ?? string.Empty,
    //            ra.BusinessUnitId,
    //            ra.AssignedAt);
    //    }).ToList();

    //    var rawPolicyIds = dataAccessPolicies.Select(p => p.PolicyId).ToList();
    //    var policies = await db.DataAccessPolicies
    //        .Where(p => rawPolicyIds.Contains(EF.Property<Guid>(p, "Id"))
    //                 && EF.Property<Guid>(p, "TenantId") == rawTenantId)
    //        .Select(p => new { Id = EF.Property<Guid>(p, "Id"), p.Name }) // rule 5.22
    //        .ToListAsync(ct);
    //    var policyMap = policies.ToDictionary(p => p.Id, p => p.Name);

    //    var policyDtos = dataAccessPolicies.Select(udap => new UserDataAccessPolicyDto(
    //        udap.PolicyId,
    //        policyMap.GetValueOrDefault(udap.PolicyId) ?? "Unknown",
    //        udap.AssignedAt)).ToList();

    //    return new UserDetailDto(
    //        userData.Id,
    //        userData.TenantId,
    //        userData.Email,
    //        userData.FullName,
    //        userData.IsActive,
    //        userData.CreatedAt,
    //        roleAssignmentDtos,
    //        policyDtos);
    //}
    GetUserDetailQuery query, CancellationToken ct)
    {
        var userId = new UserId(query.UserId);
        var tenantId = new TenantId(query.TenantId);

        // One single trip to the database fetches everything simultaneously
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
                // Correlate assignments inside the IQueryable provider tree
                RoleAssignments = db.UserRoleAssignments
                    .Where(ra => EF.Property<UserId>(ra, "UserId") == userId
                              && EF.Property<TenantId>(ra, "TenantId") == tenantId)
                    .Select(ra => new
                    {
                        RoleId = EF.Property<ApplicationRoleId>(ra, "RoleId").Value,
                        ra.BusinessUnitId,
                        ra.AssignedAt
                    })
                    .ToList(),
                // Correlate policies safely without the TenantId column
                DataAccessPolicies = db.UserDataAccessPolicies
                    .Where(udap => EF.Property<UserId>(udap, "UserId") == userId)
                    .Select(udap => new
                    {
                        PolicyId = EF.Property<DataAccessPolicyId>(udap, "PolicyId").Value,
                        udap.AssignedAt
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(ct);

        if (combinedData is null) return null;

        // Fetch master roles from repository
        var allRoles = await roleRepository.ListByTenantAsync(tenantId, ct);
        var roleMap = allRoles.ToDictionary(r => r.Id.Value, r => r);

        var roleAssignmentDtos = combinedData.RoleAssignments.Select(ra =>
        {
            roleMap.TryGetValue(ra.RoleId, out var role);
            return new UserRoleAssignmentDto(
                Guid.NewGuid(),
                ra.RoleId,
                role?.Name ?? "Unknown",
                role?.ContextName ?? string.Empty,
                ra.BusinessUnitId,
                ra.AssignedAt);
        }).ToList();

        // Query Master DataAccessPolicies using the pre-fetched policy IDs
        var typedPolicyIds = combinedData.DataAccessPolicies.Select(p => new DataAccessPolicyId(p.PolicyId)).ToList();
        var policies = await db.DataAccessPolicies
            .Where(p => typedPolicyIds.Contains(EF.Property<DataAccessPolicyId>(p, "Id"))
                     && EF.Property<TenantId>(p, "TenantId") == tenantId)
            .Select(p => new { Id = EF.Property<DataAccessPolicyId>(p, "Id").Value, p.Name })
            .ToListAsync(ct);
        var policyMap = policies.ToDictionary(p => p.Id, p => p.Name);

        var policyDtos = combinedData.DataAccessPolicies.Select(udap => new UserDataAccessPolicyDto(
            udap.PolicyId,
            policyMap.GetValueOrDefault(udap.PolicyId) ?? "Unknown",
            udap.AssignedAt)).ToList();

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

// ─── ListApplicationRolesQueryHandler ────────────────────────────────────────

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

// ─── ListDataAccessPoliciesQueryHandler ──────────────────────────────────────

internal sealed class ListDataAccessPoliciesQueryHandler(IDataAccessPolicyRepository policyRepository)
    : IRequestHandler<ListDataAccessPoliciesQuery, IReadOnlyList<DataAccessPolicyDto>>
{
    public async Task<IReadOnlyList<DataAccessPolicyDto>> Handle(
        ListDataAccessPoliciesQuery query, CancellationToken ct)
    {
        var policies = await policyRepository.ListByTenantAsync(new TenantId(query.TenantId), ct);
        return policies.Select(p => new DataAccessPolicyDto(
                p.Id.Value, p.Name,
                p.AllowedBusinessUnitIds.Ids.ToList(),
                p.AllowedLegalEntityIds.Ids.ToList()))
                .ToList();
    }
}

// ─── GetDataAccessPolicyQueryHandler ─────────────────────────────────────────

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
                                        policy.Id.Value, policy.Name,
                                        policy.AllowedBusinessUnitIds.Ids.ToList(),
                                        policy.AllowedLegalEntityIds.Ids.ToList());
    }
}

// =============================================================================
// COMMAND HANDLERS — User
// =============================================================================

// ─── CreateUserHandler ────────────────────────────────────────────────────────

internal sealed class CreateUserHandler(IUserRepository userRepo, IPasswordHasher<User> hasher)
                                                                        : IRequestHandler<CreateUserCommand, Guid>
{
    public async Task<Guid> Handle(CreateUserCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);

        if (await userRepo.ExistsByEmailAsync(cmd.Email, tenantId, ct))
            throw new InvalidOperationException(
                $"A user with email '{cmd.Email}' already exists in this tenant.");

        // User() constructor is private (EF pattern).
        // Generic Activator.CreateInstance<T>() requires a PUBLIC ctor — use the
        // non-generic overload with nonPublic:true to bypass the access modifier.
        var placeholder = (User)Activator.CreateInstance(typeof(User), nonPublic: true)!;
        var hash = hasher.HashPassword(placeholder, cmd.Password);
        var credential = HashedCredential.From(hash, PasswordHashAlgorithm.Pbkdf2);

        var user = User.Create(tenantId, cmd.Email, cmd.FullName, credential);
        await userRepo.AddAsync(user, ct);
        return user.Id.Value;
    }
}


// ─── UpdateUserFullNameHandler ────────────────────────────────────────────────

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

// ─── DeactivateUserHandler ────────────────────────────────────────────────────

internal sealed class DeactivateUserHandler(IUserRepository userRepo)
    : IRequestHandler<DeactivateUserCommand, Unit>
{
    public async Task<Unit> Handle(DeactivateUserCommand cmd, CancellationToken ct)
    {
        if (cmd.UserId == cmd.RequestingUserId)
            throw new InvalidOperationException(
                "A user cannot deactivate their own account.");

        var user = await userRepo.FindByIdAsync(
            new UserId(cmd.UserId), new TenantId(cmd.TenantId), ct)
            ?? throw new InvalidOperationException($"User {cmd.UserId} not found.");

        user.Deactivate();
        await userRepo.UpdateAsync(user, ct);
        return Unit.Value;
    }
}

// ─── ReactivateUserHandler ────────────────────────────────────────────────────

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

// ─── ResetUserPasswordHandler ─────────────────────────────────────────────────

internal sealed class ResetUserPasswordHandler(
    IUserRepository userRepo,
    IPasswordHasher<User> hasher)
    : IRequestHandler<ResetUserPasswordCommand, Unit>
{
    public async Task<Unit> Handle(ResetUserPasswordCommand cmd, CancellationToken ct)
    {
        var user = await userRepo.FindByIdAsync(
            new UserId(cmd.UserId), new TenantId(cmd.TenantId), ct)
            ?? throw new InvalidOperationException($"User {cmd.UserId} not found.");

        var hash = hasher.HashPassword(user, cmd.NewPassword);
        var credential = HashedCredential.From(hash, PasswordHashAlgorithm.Pbkdf2);
        user.ResetPassword(credential);
        await userRepo.UpdateAsync(user, ct);
        return Unit.Value;
    }
}

// ─── ChangeUserPasswordHandler ────────────────────────────────────────────────

internal sealed class ChangeUserPasswordHandler(
    IUserRepository userRepo,
    IPasswordHasher<User> hasher)
    : IRequestHandler<ChangeUserPasswordCommand, Unit>
{
    public async Task<Unit> Handle(ChangeUserPasswordCommand cmd, CancellationToken ct)
    {
        var user = await userRepo.FindByIdAsync(
            new UserId(cmd.UserId), new TenantId(cmd.TenantId), ct)
            ?? throw new InvalidOperationException($"User {cmd.UserId} not found.");

        var result = hasher.VerifyHashedPassword(
            user, user.PasswordCredential.Hash, cmd.CurrentPassword);

        if (result == PasswordVerificationResult.Failed)
            throw new InvalidOperationException("Current password is incorrect.");

        var newHash = hasher.HashPassword(user, cmd.NewPassword);
        var credential = HashedCredential.From(newHash, PasswordHashAlgorithm.Pbkdf2);
        user.ChangePassword(credential);
        await userRepo.UpdateAsync(user, ct);
        return Unit.Value;
    }
}

// =============================================================================
// COMMAND HANDLERS — Role Assignment
// =============================================================================

// ─── AssignRoleToUserHandler ──────────────────────────────────────────────────

internal sealed class AssignRoleToUserHandler(
    IUserRepository userRepo,
    IApplicationRoleRepository roleRepo)
    : IRequestHandler<AssignRoleToUserCommand, Guid>
{
    public async Task<Guid> Handle(AssignRoleToUserCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var roleId = new ApplicationRoleId(cmd.RoleId);

        // Verify role exists in this tenant before mutating user aggregate
        _ = await roleRepo.FindByIdAsync(roleId, tenantId, ct)
            ?? throw new InvalidOperationException($"Role {cmd.RoleId} not found.");

        // Load with assignments so idempotency guard in User.AssignRole fires correctly
        var user = await userRepo.FindByIdWithAssignmentsAsync(
            new UserId(cmd.UserId), tenantId, ct)
            ?? throw new InvalidOperationException($"User {cmd.UserId} not found.");

        var assignment = user.AssignRole(roleId, cmd.BusinessUnitId);
        await userRepo.UpdateAsync(user, ct);
        return assignment.Id.Value;
    }
}

// ─── RevokeRoleFromUserHandler ────────────────────────────────────────────────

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

        // Locate by natural key (RoleId + BusinessUnitId) — AssignmentId is ephemeral
        // (shadow int __EFId, not stable). A user can hold the same role in multiple
        // BUs, so matching on RoleId alone revokes the wrong assignment.
        var assignment = user.RoleAssignments
            .FirstOrDefault(ra => ra.RoleId == roleId && ra.BusinessUnitId == cmd.BusinessUnitId)
            ?? throw new InvalidOperationException(
                $"No assignment found for role {cmd.RoleId} in business unit {cmd.BusinessUnitId}.");

        user.RevokeRole(assignment.Id);
        await userRepo.UpdateAsync(user, ct);
        return Unit.Value;
    }
}

// =============================================================================
// COMMAND HANDLERS — ApplicationRole
// =============================================================================

// ─── CreateApplicationRoleHandler ────────────────────────────────────────────

internal sealed class CreateApplicationRoleHandler(IApplicationRoleRepository roleRepo)
    : IRequestHandler<CreateApplicationRoleCommand, Guid>
{
    public async Task<Guid> Handle(CreateApplicationRoleCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);

        var existing = await roleRepo.FindByNameAsync(cmd.Name, tenantId, ct);
        if (existing is not null)
            throw new InvalidOperationException(
                $"A role named '{cmd.Name}' already exists in this tenant.");

        var role = ApplicationRole.Create(
            tenantId, cmd.Name, cmd.Description,
            cmd.ContextName, cmd.IsSystemRole, cmd.Permissions);

        await roleRepo.AddAsync(role, ct);
        return role.Id.Value;
    }
}

// ─── DeleteApplicationRoleHandler ────────────────────────────────────────────
// Requires IApplicationRoleRepository.DeleteAsync — see note in SecurityRepositories.cs.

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

// =============================================================================
// COMMAND HANDLERS — DataAccessPolicy
// =============================================================================

// ─── CreateDataAccessPolicyHandler ───────────────────────────────────────────

internal sealed class CreateDataAccessPolicyHandler(IDataAccessPolicyRepository policyRepo)
    : IRequestHandler<CreateDataAccessPolicyCommand, Guid>
{
    public async Task<Guid> Handle(CreateDataAccessPolicyCommand cmd, CancellationToken ct)
    {
        var policy = DataAccessPolicy.Create(
            new TenantId(cmd.TenantId),
            cmd.Name,
            cmd.AllowedBusinessUnitIds,
            cmd.AllowedLegalEntityIds);

        await policyRepo.AddAsync(policy, ct);
        return policy.Id.Value;
    }
}

// ─── UpdateDataAccessPolicyHandler ───────────────────────────────────────────

internal sealed class UpdateDataAccessPolicyHandler(IDataAccessPolicyRepository policyRepo)
    : IRequestHandler<UpdateDataAccessPolicyCommand, Unit>
{
    public async Task<Unit> Handle(UpdateDataAccessPolicyCommand cmd, CancellationToken ct)
    {
        var policy = await policyRepo.FindByIdAsync(
            new DataAccessPolicyId(cmd.PolicyId), new TenantId(cmd.TenantId), ct)
            ?? throw new InvalidOperationException($"Policy {cmd.PolicyId} not found.");

        policy.Update(cmd.Name, cmd.AllowedBusinessUnitIds, cmd.AllowedLegalEntityIds);
        await policyRepo.UpdateAsync(policy, ct);
        return Unit.Value;
    }
}

// ─── AssignDataAccessPolicyToUserHandler ─────────────────────────────────────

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

// ─── RevokeDataAccessPolicyFromUserHandler ────────────────────────────────────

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