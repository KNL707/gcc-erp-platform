using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Commands;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SecurityAndAccess.Application.Handlers;

// ─── ListUsersQueryHandler ────────────────────────────────────────────────────

/// <summary>
/// Reads directly from SecurityDbContext — no repository abstraction for queries (CQRS read side).
/// The handler takes ISecurityQueryContext to keep EF out of the Domain layer.
/// </summary>
internal sealed class ListUsersQueryHandler(ISecurityQueryContext db)
    : IRequestHandler<ListUsersQuery, PagedResult<UserSummaryDto>>
{
    public async Task<PagedResult<UserSummaryDto>> Handle(ListUsersQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        var q = db.Users.Where(u => u.TenantId == tenantId);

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
                u.Id.Value,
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
    public async Task<UserDetailDto?> Handle(GetUserDetailQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var userId = new UserId(query.UserId);

        var user = await db.Users
            .Include(u => u.RoleAssignments)
            .Include(u => u.DataAccessPolicies)
            .FirstOrDefaultAsync(u => u.Id == userId && u.TenantId == tenantId, ct);

        if (user is null) return null;

        // Load all roles for this tenant to build role name lookup
        var allRoles = await roleRepository.ListByTenantAsync(tenantId, ct);
        var roleMap = allRoles.ToDictionary(r => r.Id, r => r);

        var roleAssignmentDtos = user.RoleAssignments.Select(ra =>
        {
            roleMap.TryGetValue(ra.RoleId, out var role);
            return new UserRoleAssignmentDto(
                ra.Id.Value,
                ra.RoleId.Value,
                role?.Name ?? "Unknown",
                role?.ContextName ?? string.Empty,
                ra.BusinessUnitId,
                ra.AssignedAt);
        }).ToList();

        // Load policy names for data access policies
        var policyIds = user.DataAccessPolicies.Select(p => p.PolicyId).ToList();
        var policies = await db.DataAccessPolicies
            .Where(p => policyIds.Contains(p.Id) && p.TenantId == tenantId)
            .ToListAsync(ct);
        var policyMap = policies.ToDictionary(p => p.Id, p => p);

        var policyDtos = user.DataAccessPolicies.Select(udap =>
        {
            policyMap.TryGetValue(udap.PolicyId, out var pol);
            return new UserDataAccessPolicyDto(
                udap.PolicyId.Value,
                pol?.Name ?? "Unknown",
                udap.AssignedAt);
        }).ToList();

        return new UserDetailDto(
            user.Id.Value,
            user.TenantId.Value,
            user.Email,
            user.FullName,
            user.IsActive,
            user.CreatedAt,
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
        var tenantId = new TenantId(query.TenantId);
        var roles = await roleRepository.ListByTenantAsync(tenantId, ct);

        return roles.Select(r => new ApplicationRoleDto(
            r.Id.Value,
            r.Name,
            r.Description,
            r.ContextName,
            r.IsSystemRole,
            r.Permissions.Permissions.ToList()))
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
        var tenantId = new TenantId(query.TenantId);
        var policies = await policyRepository.ListByTenantAsync(tenantId, ct);

        return policies.Select(p => new DataAccessPolicyDto(
            p.Id.Value,
            p.Name,
            p.AllowedBusinessUnitIds.Ids.ToList(),
            p.AllowedLegalEntityIds.Ids.ToList()))
            .ToList();
    }
}

// ─── GetDataAccessPolicyQueryHandler ─────────────────────────────────────────

internal sealed class GetDataAccessPolicyQueryHandler(IDataAccessPolicyRepository policyRepository)
    : IRequestHandler<GetDataAccessPolicyQuery, DataAccessPolicyDto?>
{
    public async Task<DataAccessPolicyDto?> Handle(GetDataAccessPolicyQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var policyId = new DataAccessPolicyId(query.PolicyId);

        var policy = await policyRepository.FindByIdAsync(policyId, tenantId, ct);
        if (policy is null) return null;

        return new DataAccessPolicyDto(
            policy.Id.Value,
            policy.Name,
            policy.AllowedBusinessUnitIds.Ids.ToList(),
            policy.AllowedLegalEntityIds.Ids.ToList());
    }
}

// ─── ISecurityQueryContext ────────────────────────────────────────────────────
// Interface allows query handlers to query EF without depending on the concrete DbContext type.
// Lives in Application layer — implemented by SecurityDbContext in Infrastructure.

public interface ISecurityQueryContext
{
    IQueryable<Domain.Aggregates.User> Users { get; }
    IQueryable<Domain.Aggregates.ApplicationRole> ApplicationRoles { get; }
    IQueryable<Domain.Aggregates.DataAccessPolicy> DataAccessPolicies { get; }
}

internal sealed class CreateApplicationRoleHandler(IApplicationRoleRepository roleRepo)
    : IRequestHandler<CreateApplicationRoleCommand, Guid>
{
    public async Task<Guid> Handle(CreateApplicationRoleCommand cmd, CancellationToken ct)
    {
        var tenantId = new TenantId(cmd.TenantId);
        var role = ApplicationRole.Create(tenantId, cmd.Name, cmd.Description,
                       cmd.ContextName, cmd.IsSystemRole, cmd.Permissions);
        await roleRepo.AddAsync(role, ct);
        return role.Id.Value;
    }
}