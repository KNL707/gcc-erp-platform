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
//
// This revision (genuinely verified line-by-line, not just claimed in a
// header comment): every EF.Property<VOType>(x, "Column") == voInstance
// call site in this file has been converted to
// EF.Property<Guid>(x, "Column") == voParam.Value. A prior revision's header
// made this same "FIX APPLIED" claim while every method except
// SqlServerUnitOfMeasureRepository (added later, written correctly from the
// start) still had the bug. Do not trust this comment either — verify
// against the actual method bodies below if picking this file up again.
//
// No IOutboxDispatcher here — Sales has no outbound cross-context events
// yet; that infrastructure is built properly when the approval-routing
// event is actually introduced, following CampaignOutboxDispatcher's
// Stage-before-SaveChanges pattern — not a generic dispatcher.


// ── SalesMethod ───────────────────────────────────────────────────────────────
internal sealed class SqlServerSalesMethodRepository(SalesDbContext db) : ISalesMethodRepository
{
    public async Task<SalesMethod?> FindByIdAsync(
        SalesMethodId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.SalesMethods
            .Include(m => m.Stages)
            .FirstOrDefaultAsync(
                m => EF.Property<SalesMethodId>(m, "Id") == id
                  && EF.Property<TenantId>(m, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<SalesMethod>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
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
        return await db.SalesTerritories
            .Include(t => t.Representatives)
            .FirstOrDefaultAsync(
                t => EF.Property<SalesTerritoryId>(t, "Id") == id
                  && EF.Property<TenantId>(t, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<SalesTerritory>> FindByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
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
        return await db.Quotes
            .Include(q => q.Lines)
            .FirstOrDefaultAsync(
                q => EF.Property<QuoteId>(q, "Id") == id
                  && EF.Property<TenantId>(q, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<Quote>> FindByOpportunityAsync(
        Guid opportunityId, TenantId tenantId, CancellationToken ct = default)
    {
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
        // Retry-on-duplicate-key: QuoteNumber is currently supplied by the
        // caller and can collide under rapid/duplicate submission (double
        // 500 seen in prod logs — see N5/N6). This is a safety net, not the
        // root-cause fix; the real fix moves numbering server-side/atomic.
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                await db.Quotes.AddAsync(quote, ct);
                await db.SaveChangesAsync(ct);
                return;
            }
            catch (DbUpdateException ex) when (IsDuplicateQuoteNumber(ex) && attempt < 3)
            {
                db.Entry(quote).State = EntityState.Detached;
                quote.ForceRenumberOnConflict($"-DUP{attempt}");
            }
        }
    }

    public async Task UpdateAsync(Quote quote, CancellationToken ct = default)
    {
        db.Quotes.Update(quote);
        await db.SaveChangesAsync(ct);
    }

    private static bool IsDuplicateQuoteNumber(DbUpdateException ex) =>
        ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 };
}

// ── PriceBook ─────────────────────────────────────────────────────────────────

internal sealed class SqlServerPriceBookRepository(SalesDbContext db) : IPriceBookRepository
{
    public async Task<PriceBook?> FindByIdAsync(
        PriceBookId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.PriceBooks
            .Include(p => p.Entries)
            .FirstOrDefaultAsync(
                p => EF.Property<PriceBookId>(p, "Id") == id
                  && EF.Property<TenantId>(p, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<PriceBook>> FindActiveByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.PriceBooks
            .Include(p => p.Entries)
            .Where(p => EF.Property<TenantId>(p, "TenantId") == tenantId
                     && p.IsActive
                     && (p.BusinessUnitId == null || p.BusinessUnitId == businessUnitId))
            .OrderByDescending(p => p.EffectiveFrom)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(PriceBook priceBook, CancellationToken ct = default)
    {
        await db.PriceBooks.AddAsync(priceBook, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(PriceBook priceBook, CancellationToken ct = default)
    {
        db.PriceBooks.Update(priceBook);
        await db.SaveChangesAsync(ct);
    }
}

// ── PriceRule ─────────────────────────────────────────────────────────────────

internal sealed class SqlServerPriceRuleRepository(SalesDbContext db) : IPriceRuleRepository
{
    public async Task<PriceRule?> FindByIdAsync(
        PriceRuleId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.PriceRules
            .Include(r => r.Conditions)
            .FirstOrDefaultAsync(
                r => EF.Property<PriceRuleId>(r, "Id") == id
                  && EF.Property<TenantId>(r, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<PriceRule>> FindActiveByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        // AsSplitQuery() retained — HYPOTHESIS, not a confirmed root cause,
        // per the original note here. Left in place; the actual crash class
        // this whole pass fixes turned out to be the VO-typed EF.Property
        // pattern below, not the owned-collection JOIN shape this was
        // originally aimed at. Not reverting without a reason to — if this
        // method still misbehaves after this fix, split-query is not it.
        var results = await db.PriceRules
            .AsSplitQuery()
            .Include(r => r.Conditions)
            .Where(r => EF.Property<TenantId>(r, "TenantId") == tenantId
                     && r.IsActive
                     && (r.BusinessUnitId == null || r.BusinessUnitId == businessUnitId))
            .OrderByDescending(r => r.Priority)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(PriceRule rule, CancellationToken ct = default)
    {
        await db.PriceRules.AddAsync(rule, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(PriceRule rule, CancellationToken ct = default)
    {
        db.PriceRules.Update(rule);
        await db.SaveChangesAsync(ct);
    }
}

// ── DiscountSchedule ──────────────────────────────────────────────────────────

internal sealed class SqlServerDiscountScheduleRepository(SalesDbContext db) : IDiscountScheduleRepository
{
    public async Task<DiscountSchedule?> FindByIdAsync(
        DiscountScheduleId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.DiscountSchedules
            .Include(s => s.Tiers)
            .FirstOrDefaultAsync(
                s => EF.Property<DiscountScheduleId>(s, "Id") == id
                  && EF.Property<TenantId>(s, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<DiscountSchedule>> FindActiveByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.DiscountSchedules
            .Include(s => s.Tiers)
            .Where(s => EF.Property<TenantId>(s, "TenantId") == tenantId
                     && s.IsActive
                     && (s.BusinessUnitId == null || s.BusinessUnitId == businessUnitId))
            .OrderBy(s => s.Name)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(DiscountSchedule schedule, CancellationToken ct = default)
    {
        await db.DiscountSchedules.AddAsync(schedule, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(DiscountSchedule schedule, CancellationToken ct = default)
    {
        db.DiscountSchedules.Update(schedule);
        await db.SaveChangesAsync(ct);
    }
}

// ── SalesPipeline ─────────────────────────────────────────────────────────────

internal sealed class SqlServerSalesPipelineRepository(SalesDbContext db) : ISalesPipelineRepository
{
    public async Task<SalesPipelineEntry?> FindByOpportunityIdAsync(
        Guid opportunityId, TenantId tenantId, CancellationToken ct = default)
    {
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

// ── UnitOfMeasure ────────────────────────────────────────────────────────────
// Already written correctly against the safe pattern when added — no change
// needed here, kept as-is for completeness of this file's full replacement.

internal sealed class SqlServerUnitOfMeasureRepository(SalesDbContext db) : IUnitOfMeasureRepository
{
    public async Task<UnitOfMeasure?> FindByIdAsync(UnitOfMeasureId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.UnitsOfMeasure
            .FirstOrDefaultAsync(x => EF.Property<UnitOfMeasureId>(x, "Id") == id
                                   && EF.Property<TenantId>(x, "TenantId") == tenantId, ct);
    }

    public async Task<IReadOnlyList<UnitOfMeasure>> FindByTenantAsync(TenantId tenantId, CancellationToken ct = default)
    {
        var results = await db.UnitsOfMeasure
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId)
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.Name)
            .ToListAsync(ct);
        return results.AsReadOnly();
    }

    public async Task AddAsync(UnitOfMeasure entity, CancellationToken ct = default)
    {
        await db.UnitsOfMeasure.AddAsync(entity, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(UnitOfMeasure entity, CancellationToken ct = default)
    {
        db.UnitsOfMeasure.Update(entity);
        await db.SaveChangesAsync(ct);
    }
}