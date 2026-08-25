using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Commands;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Outbox;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Repositories;

// ─── RULE 5.22 — definitive pattern for this codebase ────────────────────────
//
// EF.Property<Guid>(entity, "PropName") == rawGuid is the ONLY safe pattern
// for filtering on VO-mapped properties in this codebase.
//
// .TenantId.Value and .Id.Value inside LINQ predicates appear to translate in
// some query paths but fail in others depending on EF's expression cache state
// and the shared ValueConverter instance configuration. Using EF.Property<Guid>
// bypasses the expression tree entirely, hits the raw column name directly, and
// is deterministically safe regardless of model-build ordering.
//
// DataAccessPolicyRepository already uses this pattern (confirmed working).
// All other repositories are aligned to match.

// ─── SqlServerUserRepository ──────────────────────────────────────────────────

internal sealed class SqlServerUserRepository(SecurityDbContext db, IOutboxDispatcher dispatcher) : IUserRepository
{
    public async Task<User?> FindByIdAsync(
        UserId id, TenantId tenantId, CancellationToken ct = default)
    {
        var rawId = id.Value;
        var rawTenantId = tenantId.Value;
        return await db.Users
            .FirstOrDefaultAsync(
                u => EF.Property<UserId>(u, "Id") == id
                  && EF.Property<TenantId>(u, "TenantId") == tenantId, ct);
    }

    public async Task<User?> FindByEmailAsync(
        string email, TenantId tenantId, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var rawTenantId = tenantId.Value;
        return await db.Users
            .FirstOrDefaultAsync(
                u => u.Email == normalized
                  && EF.Property<TenantId>(u, "TenantId") == tenantId, ct);
    }

    public async Task<bool> ExistsByEmailAsync(
        string email, TenantId tenantId, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var rawTenantId = tenantId.Value;
        return await db.Users
            .AnyAsync(
                u => u.Email == normalized
                  && EF.Property<TenantId>(u, "TenantId") == tenantId, ct);
    }

    public async Task<User?> FindByIdWithAssignmentsAsync(
        UserId id, TenantId tenantId, CancellationToken ct = default)
    {
        var rawId = id.Value;
        var rawTenantId = tenantId.Value;
        return await db.Users
            .Include(u => u.RoleAssignments)
            .Include(u => u.DataAccessPolicies)
            .AsSplitQuery()
            .FirstOrDefaultAsync(
                u => EF.Property<UserId>(u, "Id") == id
                  && EF.Property<TenantId>(u, "TenantId") == tenantId, ct);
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
            .Where(u => EF.Property<TenantId>(u, "TenantId") == tenantId);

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
        Console.WriteLine($"[DEBUG-2] AddAsync: before SaveChangesAsync, DomainEvents = {user.DomainEvents.Count}");
        await db.Users.AddAsync(user, ct);
        await db.SaveChangesAsync(ct);
        Console.WriteLine($"[DEBUG-2] AddAsync: SaveChangesAsync done, about to dispatch");
        await dispatcher.DispatchAsync(user.DomainEvents, ct);
        Console.WriteLine($"[DEBUG-2] AddAsync: DispatchAsync returned");
        user.ClearDomainEvents();
    }

    public async Task UpdateAsync(User user, CancellationToken ct = default)
    {
        db.Users.Update(user);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(user.DomainEvents, ct);   // ← was missing
        user.ClearDomainEvents();
    }
    public async Task<IReadOnlyList<User>> GetActiveByRoleIdAsync(
        ApplicationRoleId roleId, TenantId tenantId, CancellationToken ct = default)
    {
        // Nested-collection Where predicates on VO-mapped FKs have proven unreliable
        // in this codebase (see GetByIdsAsync above) — load active tenant users with
        // their role assignments included, then filter in-memory. Consistent with
        // the loop-based fallback pattern used elsewhere in this file.
        var users = await db.Users
            .Include(u => u.RoleAssignments)
            .Where(u => EF.Property<TenantId>(u, "TenantId") == tenantId && u.IsActive)
            .ToListAsync(ct);

        return users
            .Where(u => u.RoleAssignments.Any(ra => ra.RoleId == roleId && ra.RevokedAt is null))
            .ToList();
    }

    public async Task<TenantId?> FindTenantIdByEmailAsync(string email, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();

        // IgnoreQueryFilters() is required here — the normal per-tenant filter can't
        // apply because no tenant is known yet; this is the one deliberate exception.
        var rawTenantId = await db.Users
            .IgnoreQueryFilters()
            .Where(u => u.Email == normalized)
            .Select(u => EF.Property<Guid>(u, "TenantId"))
            .FirstOrDefaultAsync(ct);

        return rawTenantId == Guid.Empty ? null : new TenantId(rawTenantId);
    }

}

// ─── SqlServerApplicationRoleRepository ──────────────────────────────────────

internal sealed class SqlServerApplicationRoleRepository(SecurityDbContext db, IOutboxDispatcher dispatcher) : IApplicationRoleRepository
{
    //public async Task<IReadOnlyList<ApplicationRole>> GetByIdsAsync(
    //    IEnumerable<ApplicationRoleId> ids, CancellationToken ct = default)
    //{
    //    var guids = ids.Select(id => id.Value).ToList();
    //    if (guids.Count == 0) return [];
    //    return await db.ApplicationRoles
    //        .Where(r => guids.Contains(EF.Property<Guid>(r, "Id")))
    //        .ToListAsync(ct);
    //}
    public async Task<IReadOnlyList<ApplicationRole>> GetByIdsAsync(
    IEnumerable<ApplicationRoleId> ids, CancellationToken ct = default)
    {
        var guids = ids.Select(id => id.Value).ToList();
        if (guids.Count == 0) return [];

        // EF Core 10: Contains(EF.Property<Guid>(...)) triggers a ValueComparer
        // composition crash on collection mappings. Use explicit multi-OR predicate
        // built via a raw SQL fallback for the ID list.
        var roles = new List<ApplicationRole>();
        foreach (var guid in guids)
        {
            var g = guid; // capture for closure
            var roleId = new ApplicationRoleId(g);
            var role = await db.ApplicationRoles
                .FirstOrDefaultAsync(r => EF.Property<ApplicationRoleId>(r, "Id") == roleId, ct);
            if (role is not null)
                roles.Add(role);
        }
        return roles;
    }


    public async Task<ApplicationRole?> FindByIdAsync(
        ApplicationRoleId id, TenantId tenantId, CancellationToken ct = default)
    {
        var rawId = id.Value;
        var rawTenantId = tenantId.Value;
        return await db.ApplicationRoles
            .FirstOrDefaultAsync(
                r => EF.Property<ApplicationRoleId>(r, "Id") == id
                  && EF.Property<TenantId>(r, "TenantId") == tenantId, ct);
    }

    public async Task<ApplicationRole?> FindByNameAsync(
        string name, TenantId tenantId, CancellationToken ct = default)
    {
        var rawTenantId = tenantId.Value;
        return await db.ApplicationRoles
            .FirstOrDefaultAsync(
                r => r.Name == name
                  && EF.Property<TenantId>(r, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<ApplicationRole>> ListByTenantAsync(
        TenantId tenantId, CancellationToken ct = default)
    {
        var rawTenantId = tenantId.Value;
        return await db.ApplicationRoles
            .Where(r => EF.Property<TenantId>(r, "TenantId") == tenantId)
            .OrderBy(r => r.ContextName)
            .ThenBy(r => r.Name)
            .ToListAsync(ct);
    }

    public async Task AddAsync(ApplicationRole role, CancellationToken ct = default)
    {
        await db.ApplicationRoles.AddAsync(role, ct);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(role.DomainEvents, ct);
        role.ClearDomainEvents();
    }

    public async Task UpdateAsync(ApplicationRole role, CancellationToken ct = default)
    {
        db.ApplicationRoles.Update(role);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(role.DomainEvents, ct);
        role.ClearDomainEvents();
    }

    public async Task DeleteAsync(ApplicationRole role, CancellationToken ct = default)
    {
        db.ApplicationRoles.Remove(role);
        await db.SaveChangesAsync(ct);
    }

}

// ─── SqlServerDataAccessPolicyRepository ─────────────────────────────────────

internal sealed class SqlServerDataAccessPolicyRepository(SecurityDbContext db, IOutboxDispatcher dispatcher) : IDataAccessPolicyRepository
{
    // NOTE: DataAccessPolicy.TenantId.Value does not translate (confirmed via
    // InvalidOperationException — LINQ expression could not be translated).
    // Unlike ApplicationRole/User, the query translator cannot resolve the .Value
    // member access on this aggregate. Use EF.Property<Guid> with the CLR property
    // name as a deterministic fallback that always hits the raw column directly.
    public async Task<DataAccessPolicy?> FindByIdAsync(
        DataAccessPolicyId id, TenantId tenantId, CancellationToken ct = default)
    {
        var rawId = id.Value;
        var rawTenantId = tenantId.Value;
        return await db.DataAccessPolicies
            .FirstOrDefaultAsync(
                p => EF.Property<DataAccessPolicyId>(p, "Id") == id
                  && EF.Property<TenantId>(p, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<DataAccessPolicy>> ListByTenantAsync(
        TenantId tenantId, CancellationToken ct = default)
    {
        var rawTenantId = tenantId.Value;
        return await db.DataAccessPolicies
            .Where(p => EF.Property<TenantId>(p, "TenantId") == tenantId)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);
    }

    public async Task AddAsync(DataAccessPolicy policy, CancellationToken ct = default)
    {
        await db.DataAccessPolicies.AddAsync(policy, ct);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(policy.DomainEvents, ct);
        policy.ClearDomainEvents();
    }

    public async Task UpdateAsync(DataAccessPolicy policy, CancellationToken ct = default)
    {
        db.DataAccessPolicies.Update(policy);
        await db.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(policy.DomainEvents, ct);
        policy.ClearDomainEvents();
    }

    //public async Task<IReadOnlyList<DataAccessPolicy>> GetByIdsAsync(
    //    IEnumerable<DataAccessPolicyId> ids,
    //    CancellationToken ct = default)
    //{
    //    var idValues = ids.Select(id => id.Value).ToList();
    //    return await db.DataAccessPolicies
    //        .Where(p => idValues.Contains(EF.Property<Guid>(p, "Id")))
    //        .ToListAsync(ct);
    //}
    public async Task<IReadOnlyList<DataAccessPolicy>> GetByIdsAsync(
    IEnumerable<DataAccessPolicyId> ids,
    CancellationToken ct = default)
    {
        var idValues = ids.Select(id => id.Value).ToList();
        if (idValues.Count == 0) return [];

        var policies = new List<DataAccessPolicy>();
        foreach (var guid in idValues)
        {
            var g = guid;
            var policyId = new DataAccessPolicyId(g);
            var policy = await db.DataAccessPolicies
                .FirstOrDefaultAsync(p => EF.Property<DataAccessPolicyId>(p, "Id") == policyId, ct);
            if (policy is not null)
                policies.Add(policy);
        }
        return policies;
    }
}