using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

// Tenant pattern: EF.Property<TenantId>(x, "TenantId") == tenantId (VO-typed), as in
// SqlServerSalesRepositories.cs. EF.Property<Guid> on a VO-mapped column crashes with IConvertible.
internal sealed class SqlServerStageProbabilityConfigRepository(SalesDbContext db)
    : IStageProbabilityConfigRepository
{
    public async Task<StageProbabilityConfig?> FindAsync(
        TenantId tenantId, Guid? businessUnitId, string stage, CancellationToken ct = default)
    {
        var q = db.StageProbabilityConfigs.AsQueryable()
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId
                        && x.Stage == stage);

        q = businessUnitId is null
            ? q.Where(x => x.BusinessUnitId == null)
            : q.Where(x => x.BusinessUnitId == businessUnitId);

        return await q.FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<StageProbabilityConfig>> ListAsync(
        TenantId tenantId, Guid? businessUnitId, CancellationToken ct = default)
    {
        var q = db.StageProbabilityConfigs.AsQueryable()
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId);

        if (businessUnitId is Guid bu)
            q = q.Where(x => x.BusinessUnitId == null || x.BusinessUnitId == bu);
        else
            q = q.Where(x => x.BusinessUnitId == null);

        return await q.OrderBy(x => x.Stage).ToListAsync(ct);
    }

    public async Task AddAsync(StageProbabilityConfig config, CancellationToken ct = default)
    {
        db.StageProbabilityConfigs.Add(config);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(StageProbabilityConfig config, CancellationToken ct = default)
    {
        db.StageProbabilityConfigs.Update(config);
        await db.SaveChangesAsync(ct);
    }
}