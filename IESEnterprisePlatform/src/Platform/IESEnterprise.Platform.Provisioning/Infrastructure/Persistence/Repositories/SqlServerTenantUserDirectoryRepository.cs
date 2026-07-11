using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Repositories;

/// <summary>
/// SQL Server implementation of ITenantUserDirectoryRepository (R2 — Subdomain-
/// First Tenant Resolution plan). Read-model only, no domain events — same idiom
/// as SqlServerTenantRepository's Tenant handling, minus the outbox publish step
/// (TenantUserDirectoryEntry raises nothing to publish).
/// </summary>
public sealed class SqlServerTenantUserDirectoryRepository(
    PlatformDbContext dbContext) : ITenantUserDirectoryRepository
{
    public async Task AddAsync(
        TenantUserDirectoryEntry entry, CancellationToken cancellationToken = default)
    {
        await dbContext.TenantUserDirectoryEntries.AddAsync(entry, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TenantUserDirectoryEntry>> FindByEmailAsync(
        string email, CancellationToken cancellationToken = default) =>
        await dbContext.TenantUserDirectoryEntries
            .Where(e => e.Email == email)
            .ToListAsync(cancellationToken);

    public async Task<bool> ExistsAsync(
        string email, Guid tenantId, CancellationToken cancellationToken = default) =>
        await dbContext.TenantUserDirectoryEntries
            .AnyAsync(e => e.Email == email && e.TenantId == tenantId, cancellationToken);
}