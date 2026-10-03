using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerCampaignSpendItemRepository(MarketingDbContext db)
    : ICampaignSpendItemRepository
{
    public async Task<CampaignSpendItem?> FindByIdAsync(
        CampaignSpendItemId id, TenantId tenantId, CancellationToken ct) =>
        await db.CampaignSpendItems
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId && !x.IsDeleted, ct);

    public async Task<IReadOnlyList<CampaignSpendItem>> ListByCampaignAsync(
        Guid campaignId, TenantId tenantId, CancellationToken ct) =>
        await db.CampaignSpendItems
            .Where(x => x.TenantId == tenantId && x.CampaignId == campaignId && !x.IsDeleted)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

    public async Task<(decimal Actual, decimal Committed)> SumByCampaignAsync(
        Guid campaignId, TenantId tenantId, CancellationToken ct)
    {
        var rows = await db.CampaignSpendItems
            .Where(x => x.TenantId == tenantId && x.CampaignId == campaignId && !x.IsDeleted)
            .GroupBy(x => x.Type)
            .Select(g => new { Type = g.Key, Total = g.Sum(x => x.Amount) })
            .ToListAsync(ct);

        decimal actual = 0, committed = 0;
        foreach (var r in rows)
        {
            if (r.Type == Domain.ValueObjects.SpendType.Actual) actual = r.Total;
            else if (r.Type == Domain.ValueObjects.SpendType.Committed) committed = r.Total;
        }
        return (actual, committed);
    }

    public async Task AddAsync(CampaignSpendItem item, CancellationToken ct)
    {
        await db.CampaignSpendItems.AddAsync(item, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(CampaignSpendItem item, CancellationToken ct)
    {
        db.CampaignSpendItems.Update(item);
        await db.SaveChangesAsync(ct);
    }
}
