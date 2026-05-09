using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

// ── SalesMethod ───────────────────────────────────────────────────────────────

internal sealed class SqlServerSalesMethodRepository(SalesDbContext db) : ISalesMethodRepository
{
    public async Task<SalesMethod?> FindByIdAsync(SalesMethodId id, TenantId tenantId, CancellationToken ct = default)
        // Global query filter already applies TenantId — explicit check is defence-in-depth
        => await db.SalesMethods
            .Include("_stages")
            .FirstOrDefaultAsync(m => m.Id == id && m.TenantId == tenantId, ct);

    public async Task AddAsync(SalesMethod method, CancellationToken ct = default)
        => await db.SalesMethods.AddAsync(method, ct);

    public async Task UpdateAsync(SalesMethod method, CancellationToken ct = default)
    {
        db.SalesMethods.Update(method);
        await db.SaveChangesAsync(ct);
    }
}

// ── SalesTerritory ────────────────────────────────────────────────────────────

internal sealed class SqlServerSalesTerritoryRepository(SalesDbContext db) : ISalesTerritoryRepository
{
    public async Task<SalesTerritory?> FindByIdAsync(SalesTerritoryId id, TenantId tenantId, CancellationToken ct = default)
        => await db.SalesTerritories
            .Include("_representatives")
            .FirstOrDefaultAsync(t => t.Id == id && t.TenantId == tenantId, ct);

    public async Task AddAsync(SalesTerritory territory, CancellationToken ct = default)
        => await db.SalesTerritories.AddAsync(territory, ct);

    public async Task UpdateAsync(SalesTerritory territory, CancellationToken ct = default)
    {
        db.SalesTerritories.Update(territory);
        await db.SaveChangesAsync(ct);
    }
}

// ── Quote ─────────────────────────────────────────────────────────────────────

internal sealed class SqlServerQuoteRepository(SalesDbContext db) : IQuoteRepository
{
    public async Task<Quote?> FindByIdAsync(QuoteId id, TenantId tenantId, CancellationToken ct = default)
        => await db.Quotes
            .Include("_lines")
            .FirstOrDefaultAsync(q => q.Id == id && q.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<Quote>> FindByOpportunityAsync(Guid opportunityId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.Quotes
            .Include("_lines")
            .Where(q => q.OpportunityId == opportunityId && q.TenantId == tenantId)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(Quote quote, CancellationToken ct = default)
        => await db.Quotes.AddAsync(quote, ct);

    public async Task UpdateAsync(Quote quote, CancellationToken ct = default)
    {
        db.Quotes.Update(quote);
        await db.SaveChangesAsync(ct);
    }
}

// ── PriceList ─────────────────────────────────────────────────────────────────

internal sealed class SqlServerPriceListRepository(SalesDbContext db) : IPriceListRepository
{
    public async Task<PriceList?> FindByIdAsync(PriceListId id, TenantId tenantId, CancellationToken ct = default)
        => await db.PriceLists
            .Include("_items")
            .FirstOrDefaultAsync(p => p.Id == id && p.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<PriceList>> FindActiveByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.PriceLists
            .Include("_items")
            .Where(p => p.BusinessUnitId == businessUnitId && p.TenantId == tenantId && p.IsActive)
            .OrderByDescending(p => p.EffectiveFrom)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(PriceList priceList, CancellationToken ct = default)
        => await db.PriceLists.AddAsync(priceList, ct);

    public async Task UpdateAsync(PriceList priceList, CancellationToken ct = default)
    {
        db.PriceLists.Update(priceList);
        await db.SaveChangesAsync(ct);
    }
}

// ── SalesPipeline ─────────────────────────────────────────────────────────────

internal sealed class SqlServerSalesPipelineRepository(SalesDbContext db) : ISalesPipelineRepository
{
    public async Task<SalesPipelineEntry?> FindByOpportunityIdAsync(Guid opportunityId, TenantId tenantId, CancellationToken ct = default)
        => await db.PipelineEntries
            .FirstOrDefaultAsync(e => e.OpportunityId == opportunityId && e.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<SalesPipelineEntry>> FindOpenByBusinessUnitAsync(Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.PipelineEntries
            .Where(e => e.BusinessUnitId == businessUnitId
                     && e.TenantId == tenantId
                     && !e.IsWon
                     && !e.IsLost)
            .OrderBy(e => e.CurrentStage)
            .ThenByDescending(e => e.EstimatedValue)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(SalesPipelineEntry entry, CancellationToken ct = default)
        => await db.PipelineEntries.AddAsync(entry, ct);

    public async Task UpdateAsync(SalesPipelineEntry entry, CancellationToken ct = default)
    {
        db.PipelineEntries.Update(entry);
        await db.SaveChangesAsync(ct);
    }
}
