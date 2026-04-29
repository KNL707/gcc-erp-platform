using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Repositories;

public sealed class SqlServerUserRepository(SecurityDbContext dbContext) : IUserRepository
{
    public async Task<User?> FindByIdAsync(UserId id, TenantId tenantId, CancellationToken ct = default) =>
        await dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == id && u.TenantId == tenantId, ct);

    public async Task<User?> FindByEmailAsync(string email, TenantId tenantId, CancellationToken ct = default) =>
        await dbContext.Users
            .FirstOrDefaultAsync(u =>
                u.Email == email.ToLowerInvariant() &&
                u.TenantId == tenantId, ct);

    public async Task<bool> EmailExistsAsync(string email, TenantId tenantId, CancellationToken ct = default) =>
        await dbContext.Users
            .AnyAsync(u =>
                u.Email == email.ToLowerInvariant() &&
                u.TenantId == tenantId, ct);

    public async Task AddAsync(User user, CancellationToken ct = default)
    {
        await dbContext.Users.AddAsync(user, ct);
        await dbContext.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(User user, CancellationToken ct = default)
    {
        dbContext.Users.Update(user);
        await dbContext.SaveChangesAsync(ct);
    }
}

public sealed class SqlServerApplicationRoleRepository(
    SecurityDbContext dbContext) : IApplicationRoleRepository
{
    public async Task<ApplicationRole?> FindByIdAsync(RoleId id, CancellationToken ct = default) =>
        await dbContext.ApplicationRoles
            .FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<ApplicationRole?> FindByNameAsync(string name, CancellationToken ct = default) =>
        await dbContext.ApplicationRoles
            .FirstOrDefaultAsync(r => r.Name == name, ct);

    public async Task<IReadOnlyList<ApplicationRole>> GetByIdsAsync(
        IEnumerable<RoleId> ids, CancellationToken ct = default)
    {
        var idValues = ids.Select(i => i.Value).ToList();
        return await dbContext.ApplicationRoles
            .Where(r => idValues.Contains(r.Id.Value))
            .ToListAsync(ct);
    }

    public async Task AddAsync(ApplicationRole role, CancellationToken ct = default)
    {
        await dbContext.ApplicationRoles.AddAsync(role, ct);
        await dbContext.SaveChangesAsync(ct);
    }
}