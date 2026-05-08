using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

// ─── SalesMethod ──────────────────────────────────────────────────────────────

internal sealed class SqlServerSalesMethodRepository(SalesDbContext db) : ISalesMethodRepository
{
    public async Task<SalesMethod?> GetByIdAsync(SalesMethodId id, CancellationToken ct = default)
        => await db.SalesMethods
            .Include("_stages")
            .FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task AddAsync(SalesMethod method, CancellationToken ct = default)
        => await db.SalesMethods.AddAsync(method, ct);

    public async Task SaveChangesAsync(CancellationToken ct = default)
        => await db.SaveChangesAsync(ct);
}

// ─── SalesTerritory ───────────────────────────────────────────────────────────

internal sealed class SqlServerSalesTerritoryRepository(SalesDbContext db) : ISalesTerritoryRepository
{
    public async Task<SalesTerritory?> GetByIdAsync(SalesTerritoryId id, CancellationToken ct = default)
        => await db.SalesTerritories
            .Include("_representatives")
            .FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task AddAsync(SalesTerritory territory, CancellationToken ct = default)
        => await db.SalesTerritories.AddAsync(territory, ct);

    public async Task SaveChangesAsync(CancellationToken ct = default)
        => await db.SaveChangesAsync(ct);
}

// ─── Quote ────────────────────────────────────────────────────────────────────

internal sealed class SqlServerQuoteRepository(SalesDbContext db) : IQuoteRepository
{
    public async Task<Quote?> GetByIdAsync(QuoteId id, CancellationToken ct = default)
        => await db.Quotes
            .Include("_lines")
            .FirstOrDefaultAsync(q => q.Id == id, ct);

    public async Task<IReadOnlyList<Quote>> GetByOpportunityAsync(Guid opportunityId, CancellationToken ct = default)
    {
        var results = await db.Quotes
            .Include("_lines")
            .Where(q => q.OpportunityId == opportunityId)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(Quote quote, CancellationToken ct = default)
        => await db.Quotes.AddAsync(quote, ct);

    public async Task SaveChangesAsync(CancellationToken ct = default)
        => await db.SaveChangesAsync(ct);
}

// ─── PriceList ────────────────────────────────────────────────────────────────

internal sealed class SqlServerPriceListRepository(SalesDbContext db) : IPriceListRepository
{
    public async Task<PriceList?> GetByIdAsync(PriceListId id, CancellationToken ct = default)
        => await db.PriceLists
            .Include("_items")
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<IReadOnlyList<PriceList>> GetActiveByBusinessUnitAsync(Guid businessUnitId, CancellationToken ct = default)
    {
        var results = await db.PriceLists
            .Include("_items")
            .Where(p => p.BusinessUnitId == businessUnitId && p.IsActive)
            .OrderByDescending(p => p.EffectiveFrom)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(PriceList priceList, CancellationToken ct = default)
        => await db.PriceLists.AddAsync(priceList, ct);

    public async Task SaveChangesAsync(CancellationToken ct = default)
        => await db.SaveChangesAsync(ct);
}

// ─── SalesPipeline ────────────────────────────────────────────────────────────

internal sealed class SqlServerSalesPipelineRepository(SalesDbContext db) : ISalesPipelineRepository
{
    public async Task<SalesPipelineEntry?> GetByOpportunityIdAsync(Guid opportunityId, CancellationToken ct = default)
        => await db.PipelineEntries
            .FirstOrDefaultAsync(e => e.OpportunityId == opportunityId, ct);

    public async Task<IReadOnlyList<SalesPipelineEntry>> GetOpenByBusinessUnitAsync(Guid businessUnitId, CancellationToken ct = default)
    {
        var results = await db.PipelineEntries
            .Where(e => e.BusinessUnitId == businessUnitId && !e.IsWon && !e.IsLost)
            .OrderBy(e => e.CurrentStage)
            .ThenByDescending(e => e.EstimatedValue)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(SalesPipelineEntry entry, CancellationToken ct = default)
        => await db.PipelineEntries.AddAsync(entry, ct);

    public async Task SaveChangesAsync(CancellationToken ct = default)
        => await db.SaveChangesAsync(ct);
}
