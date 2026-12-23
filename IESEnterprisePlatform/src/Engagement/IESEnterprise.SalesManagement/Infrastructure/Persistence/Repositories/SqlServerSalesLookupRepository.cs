using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerSalesLookupRepository(SalesDbContext db) : ISalesLookupRepository
{
    public async Task AddAsync(SalesLookup row, CancellationToken ct = default)
    {
        await db.SalesLookups.AddAsync(row, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(SalesLookup row, CancellationToken ct = default)
    {
        db.SalesLookups.Update(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task<SalesLookup?> FindByIdAsync(Guid id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.SalesLookups
            .FirstOrDefaultAsync(
                r => r.Id == new SalesLookupId(id)
                  && EF.Property<TenantId>(r, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<SalesLookup>> ListByTenantAsync(TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.SalesLookups
            .Where(r => EF.Property<TenantId>(r, "TenantId") == tenantId)
            .OrderBy(r => r.Category)
            .ThenBy(r => r.SortOrder)
            .ToListAsync(ct);

        return results.AsReadOnly();
    }
}
