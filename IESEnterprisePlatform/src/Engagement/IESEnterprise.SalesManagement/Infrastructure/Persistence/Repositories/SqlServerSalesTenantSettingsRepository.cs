using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerSalesTenantSettingsRepository(SalesDbContext db)
    : ISalesTenantSettingsRepository
{
    public async Task<SalesTenantSettings?> FindByTenantAsync(TenantId tenantId, CancellationToken ct = default)
    {
        return await db.Set<SalesTenantSettings>()
            .FirstOrDefaultAsync(
                s => EF.Property<TenantId>(s, "TenantId") == tenantId, ct);
    }

    public async Task AddAsync(SalesTenantSettings settings, CancellationToken ct = default)
    {
        await db.Set<SalesTenantSettings>().AddAsync(settings, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(SalesTenantSettings settings, CancellationToken ct = default)
    {
        db.Set<SalesTenantSettings>().Update(settings);
        await db.SaveChangesAsync(ct);
    }
}
