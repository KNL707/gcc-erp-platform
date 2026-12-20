using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

public sealed class SqlServerTerritoryAssignmentRuleRepository(SalesDbContext db)
    : ITerritoryAssignmentRuleRepository
{
    public async Task<IReadOnlyList<TerritoryAssignmentRule>> ListActiveByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default) =>
        await db.TerritoryAssignmentRules
            .Where(r => r.BusinessUnitId == businessUnitId
                     && r.IsActive
                     && EF.Property<TenantId>(r, "TenantId") == tenantId)
            .OrderBy(r => r.Priority)
            .ToListAsync(ct);

    public async Task AddAsync(TerritoryAssignmentRule rule, CancellationToken ct = default)
    {
        await db.TerritoryAssignmentRules.AddAsync(rule, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(TerritoryAssignmentRule rule, CancellationToken ct = default)
    {
        db.TerritoryAssignmentRules.Update(rule);
        await db.SaveChangesAsync(ct);
    }
}
