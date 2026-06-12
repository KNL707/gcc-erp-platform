using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Commands;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Repositories;

// ─── IMPLEMENTATIONS ONLY — interfaces live in Domain/Ports/Repositories/ ────
//
// CRITICAL RULE (rule 5.22):
// Never compare VO records in EF LINQ predicates:
//     .Where(u => u.TenantId == tenantId)      ← EF hits Sanitize → IConvertible crash
//     .FirstOrDefaultAsync(u => u.Id == id)    ← same crash
//
// Always use EF.Property<Guid> with a raw Guid extracted from the VO before the query:
//     var rawId = id.Value;
//     .FirstOrDefaultAsync(u => EF.Property<Guid>(u, "Id") == rawId)

// ─── SqlServerUserRepository ──────────────────────────────────────────────────

internal sealed class SqlServerUserRepository(SecurityDbContext db) : IUserRepository
{
    public async Task<User?> FindByIdAsync(
        UserId id, TenantId tenantId, CancellationToken ct = default)
    {
        var rawId = id.Value;
        var rawTenantId = tenantId.Value;
        return await db.Users
            .FirstOrDefaultAsync(
                u => EF.Property<Guid>(u, "Id") == rawId
                  && EF.Property<Guid>(u, "TenantId") == rawTenantId, ct);
    }

    public async Task<User?> FindByEmailAsync(
        string email, TenantId tenantId, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var rawTenantId = tenantId.Value;
        return await db.Users
            .FirstOrDefaultAsync(
                u => u.Email == normalized
                  && EF.Property<Guid>(u, "TenantId") == rawTenantId, ct);
    }

    public async Task<bool> ExistsByEmailAsync(
        string email, TenantId tenantId, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var rawTenantId = tenantId.Value;
        return await db.Users
            .AnyAsync(
                u => u.Email == normalized
                  && EF.Property<Guid>(u, "TenantId") == rawTenantId, ct);
    }

    public async Task<User?> FindByIdWithAssignmentsAsync(
        UserId id, TenantId tenantId, CancellationToken ct = default)
    {
        var rawId = id.Value;
        var rawTenantId = tenantId.Value;
        return await db.Users
            .Include(u => u.RoleAssignments)
            .Include(u => u.DataAccessPolicies)
            .FirstOrDefaultAsync(
                u => EF.Property<Guid>(u, "Id") == rawId
                  && EF.Property<Guid>(u, "TenantId") == rawTenantId, ct);
    }

    public async Task<PagedResult<User>> ListByTenantAsync(
        TenantId tenantId,
        bool? isActiveFilter,
        string? searchTerm,
        CancellationToken ct = default,
        int page = 1,
        int pageSize = 25)
    {
        var rawTenantId = tenantId.Value;

        var query = db.Users
            .Where(u => EF.Property<Guid>(u, "TenantId") == rawTenantId);

        if (isActiveFilter.HasValue)
            query = query.Where(u => u.IsActive == isActiveFilter.Value);

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim().ToLowerInvariant();
            query = query.Where(u =>
                u.Email.Contains(term) ||
                u.FullName.ToLower().Contains(term));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(u => u.FullName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedResult<User>(items, totalCount, page, pageSize);
    }

    public async Task AddAsync(User user, CancellationToken ct = default)
    {
        await db.Users.AddAsync(user, ct);
        await db.SaveChangesAsync(ct);
        user.ClearDomainEvents();
    }

    public async Task UpdateAsync(User user, CancellationToken ct = default)
    {
        db.Users.Update(user);
        await db.SaveChangesAsync(ct);
        user.ClearDomainEvents();
    }
}

// ─── SqlServerApplicationRoleRepository ──────────────────────────────────────

internal sealed class SqlServerApplicationRoleRepository(SecurityDbContext db) : IApplicationRoleRepository
{
    public async Task<IReadOnlyList<ApplicationRole>> GetByIdsAsync(
        IEnumerable<ApplicationRoleId> ids, CancellationToken ct = default)
    {
        var guids = ids.Select(id => id.Value).ToList();
        if (guids.Count == 0) return [];
        return await db.ApplicationRoles
            .Where(r => guids.Contains(EF.Property<Guid>(r, "Id")))
            .ToListAsync(ct);
    }

    public async Task<ApplicationRole?> FindByIdAsync(
        ApplicationRoleId id, TenantId tenantId, CancellationToken ct = default)
    {
        var rawId = id.Value;
        var rawTenantId = tenantId.Value;
        return await db.ApplicationRoles
            .FirstOrDefaultAsync(
                r => EF.Property<Guid>(r, "Id") == rawId
                  && EF.Property<Guid>(r, "TenantId") == rawTenantId, ct);
    }

    public async Task<ApplicationRole?> FindByNameAsync(
        string name, TenantId tenantId, CancellationToken ct = default)
    {
        var rawTenantId = tenantId.Value;
        return await db.ApplicationRoles
            .FirstOrDefaultAsync(
                r => r.Name == name
                  && EF.Property<Guid>(r, "TenantId") == rawTenantId, ct);
    }

    public async Task<IReadOnlyList<ApplicationRole>> ListByTenantAsync(
        TenantId tenantId, CancellationToken ct = default)
    {
        var rawTenantId = tenantId.Value;
        return await db.ApplicationRoles
            .Where(r => EF.Property<Guid>(r, "TenantId") == rawTenantId)
            .OrderBy(r => r.ContextName)
            .ThenBy(r => r.Name)
            .ToListAsync(ct);
    }

    public async Task AddAsync(ApplicationRole role, CancellationToken ct = default)
    {
        await db.ApplicationRoles.AddAsync(role, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(ApplicationRole role, CancellationToken ct = default)
    {
        db.ApplicationRoles.Update(role);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(ApplicationRole role, CancellationToken ct = default)
    {
        db.ApplicationRoles.Remove(role);
        await db.SaveChangesAsync(ct);
    }
}

// ─── SqlServerDataAccessPolicyRepository ─────────────────────────────────────

internal sealed class SqlServerDataAccessPolicyRepository(SecurityDbContext db) : IDataAccessPolicyRepository
{
    public async Task<DataAccessPolicy?> FindByIdAsync(
        DataAccessPolicyId id, TenantId tenantId, CancellationToken ct = default)
    {
        var rawId = id.Value;
        var rawTenantId = tenantId.Value;
        return await db.DataAccessPolicies
            .FirstOrDefaultAsync(
                p => EF.Property<Guid>(p, "Id") == rawId
                  && EF.Property<Guid>(p, "TenantId") == rawTenantId, ct);
    }

    public async Task<IReadOnlyList<DataAccessPolicy>> ListByTenantAsync(
        TenantId tenantId, CancellationToken ct = default)
    {
        var rawTenantId = tenantId.Value;
        return await db.DataAccessPolicies
            .Where(p => EF.Property<Guid>(p, "TenantId") == rawTenantId)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);
    }

    public async Task AddAsync(DataAccessPolicy policy, CancellationToken ct = default)
    {
        await db.DataAccessPolicies.AddAsync(policy, ct);
        await db.SaveChangesAsync(ct);
        policy.ClearDomainEvents();
    }

    public async Task UpdateAsync(DataAccessPolicy policy, CancellationToken ct = default)
    {
        db.DataAccessPolicies.Update(policy);
        await db.SaveChangesAsync(ct);
        policy.ClearDomainEvents();
    }
}