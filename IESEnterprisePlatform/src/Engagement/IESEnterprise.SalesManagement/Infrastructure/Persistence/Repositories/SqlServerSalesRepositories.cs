using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

// NOTE: SalesDbContext has NO global query filters (removed to prevent
// IConvertible/Sanitize crash in EF Core 10 — v9 rule 5.11).
// Every repository method therefore includes explicit TenantId comparisons
// using EF.Property<Guid> for defence-in-depth tenant isolation.

// ── SalesMethod ───────────────────────────────────────────────────────────────

internal sealed class SqlServerSalesMethodRepository(SalesDbContext db) : ISalesMethodRepository
{
    public async Task<SalesMethod?> FindByIdAsync(
        SalesMethodId id, TenantId tenantId, CancellationToken ct = default)
    {
        var tid = tenantId.Value;
        return await db.SalesMethods
            .Include(m => m.Stages)
            .FirstOrDefaultAsync(
                m => EF.Property<SalesMethodId>(m, "Id") == id
                  && EF.Property<TenantId>(m, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<SalesMethod>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        var tid = tenantId.Value;
        var results = await db.SalesMethods
            .Include(m => m.Stages)
            .Where(m => m.BusinessUnitId == businessUnitId
                     && EF.Property<TenantId>(m, "TenantId") == tenantId)
            .OrderBy(m => m.Name)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(SalesMethod method, CancellationToken ct = default)
    {
        await db.SalesMethods.AddAsync(method, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(SalesMethod method, CancellationToken ct = default)
    {
        db.SalesMethods.Update(method);
        await db.SaveChangesAsync(ct);
    }
}

// ── SalesTerritory ────────────────────────────────────────────────────────────

internal sealed class SqlServerSalesTerritoryRepository(SalesDbContext db) : ISalesTerritoryRepository
{
    public async Task<SalesTerritory?> FindByIdAsync(
        SalesTerritoryId id, TenantId tenantId, CancellationToken ct = default)
    {
        var tid = tenantId.Value;
        return await db.SalesTerritories
            .Include(t => t.Representatives)
            .FirstOrDefaultAsync(
                t => EF.Property<SalesTerritoryId>(t, "Id") == id
                  && EF.Property<TenantId>(t, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<SalesTerritory>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        var tid = tenantId.Value;
        var results = await db.SalesTerritories
            .Include(t => t.Representatives)
            .Where(t => t.BusinessUnitId == businessUnitId
                     && EF.Property<TenantId>(t, "TenantId") == tenantId)
            .OrderBy(t => t.Name)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(SalesTerritory territory, CancellationToken ct = default)
    {
        await db.SalesTerritories.AddAsync(territory, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(SalesTerritory territory, CancellationToken ct = default)
    {
        db.SalesTerritories.Update(territory);
        await db.SaveChangesAsync(ct);
    }
}

// ── Quote ─────────────────────────────────────────────────────────────────────

internal sealed class SqlServerQuoteRepository(SalesDbContext db) : IQuoteRepository
{
    public async Task<Quote?> FindByIdAsync(
        QuoteId id, TenantId tenantId, CancellationToken ct = default)
    {
        var tid = tenantId.Value;
        return await db.Quotes
            .Include(q => q.Lines)
            .FirstOrDefaultAsync(
                q => EF.Property<QuoteId>(q, "Id") == id
                  && EF.Property<TenantId>(q, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<Quote>> FindByOpportunityAsync(
        Guid opportunityId, TenantId tenantId, CancellationToken ct = default)
    {
        var tid = tenantId.Value;
        var results = await db.Quotes
            .Include(q => q.Lines)
            .Where(q => q.OpportunityId == opportunityId
                     && EF.Property<TenantId>(q, "TenantId") == tenantId)
            .OrderByDescending(q => q.ValidUntil)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task<IReadOnlyList<Quote>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        var tid = tenantId.Value;
        var results = await db.Quotes
            .Include(q => q.Lines)
            .Where(q => q.BusinessUnitId == businessUnitId
                     && EF.Property<TenantId>(q, "TenantId") == tenantId)
            .OrderByDescending(q => q.ValidUntil)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(Quote quote, CancellationToken ct = default)
    {
        await db.Quotes.AddAsync(quote, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Quote quote, CancellationToken ct = default)
    {
        db.Quotes.Update(quote);
        await db.SaveChangesAsync(ct);
    }
}

// ── PriceList ─────────────────────────────────────────────────────────────────

internal sealed class SqlServerPriceListRepository(SalesDbContext db) : IPriceListRepository
{
    public async Task<PriceList?> FindByIdAsync(
        PriceListId id, TenantId tenantId, CancellationToken ct = default)
    {
        var tid = tenantId.Value;
        return await db.PriceLists
            .Include(p => p.Items)
            .FirstOrDefaultAsync(
                p => EF.Property<PriceListId>(p, "Id") == id
                  && EF.Property<TenantId>(p, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<PriceList>> FindActiveByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        var tid = tenantId.Value;
        var results = await db.PriceLists
            .Include(p => p.Items)
            .Where(p => p.BusinessUnitId == businessUnitId
                     && EF.Property<TenantId>(p, "TenantId") == tenantId
                     && p.IsActive)
            .OrderByDescending(p => p.EffectiveFrom)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(PriceList priceList, CancellationToken ct = default)
    {
        await db.PriceLists.AddAsync(priceList, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(PriceList priceList, CancellationToken ct = default)
    {
        db.PriceLists.Update(priceList);
        await db.SaveChangesAsync(ct);
    }
}

// ── SalesPipeline ─────────────────────────────────────────────────────────────

internal sealed class SqlServerSalesPipelineRepository(SalesDbContext db) : ISalesPipelineRepository
{
    public async Task<SalesPipelineEntry?> FindByOpportunityIdAsync(
        Guid opportunityId, TenantId tenantId, CancellationToken ct = default)
    {
        var tid = tenantId.Value;
        return await db.PipelineEntries
            .FirstOrDefaultAsync(
                e => e.OpportunityId == opportunityId
                  && EF.Property<TenantId>(e, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<SalesPipelineEntry>> FindOpenByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        // GetPipelineQueryHandler uses Database.SqlQuery directly for this query
        // to avoid the IConvertible crash. This method exists for interface
        // compliance only and is not called by the query handlers.
        var tid = tenantId.Value;
        var results = await db.PipelineEntries
            .Where(e => e.BusinessUnitId == businessUnitId
                     && EF.Property<TenantId>(e, "TenantId") == tenantId
                     && !e.IsWon && !e.IsLost)
            .OrderBy(e => e.CurrentStage)
            .ThenByDescending(e => e.EstimatedValue)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(SalesPipelineEntry entry, CancellationToken ct = default)
    {
        await db.PipelineEntries.AddAsync(entry, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(SalesPipelineEntry entry, CancellationToken ct = default)
    {
        db.PipelineEntries.Update(entry);
        await db.SaveChangesAsync(ct);
    }
}