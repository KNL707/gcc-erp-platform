using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Queries;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public sealed record PipelineEntryDto(
    Guid OpportunityId,
    Guid AccountId,
    string AccountName,
    string OpportunityName,
    string CurrentStage,
    decimal EstimatedValue,
    decimal ProbabilityPercent,
    decimal WeightedValue,
    bool IsOpen,
    DateTimeOffset LastUpdated);

public sealed record ForecastDto(
    string Stage,
    decimal TotalEstimatedValue,
    decimal TotalWeightedValue,
    int OpportunityCount);

public sealed record QuoteSummaryDto(
    Guid QuoteId,
    string QuoteNumber,
    string Status,
    decimal TotalAmount,
    DateOnly ValidUntil);

public sealed record SalesMethodSummaryDto(
    Guid MethodId,
    string Name,
    bool IsActive,
    int StageCount);

public sealed record SalesTerritoryDto(
    Guid TerritoryId,
    string Name,
    string Type,
    string? Scope,
    bool IsActive,
    int RepCount);

public sealed record PriceListSummaryDto(
    Guid PriceListId,
    string Name,
    int Version,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    int ItemCount);

// ── Pipeline queries ──────────────────────────────────────────────────────────

[Permission("SalesTerritory:Read")]
public sealed record GetPipelineQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<PipelineEntryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

[Permission("SalesTerritory:Read")]
public sealed record GetForecastQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<ForecastDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

// ── Quote queries ─────────────────────────────────────────────────────────────

[Permission("Quote:Read")]
public sealed record ListQuotesByOpportunityQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId) : IQuery<IReadOnlyList<QuoteSummaryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

[Permission("Quote:Read")]
public sealed record ListQuotesByBusinessUnitQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid? OpportunityId = null) : IQuery<IReadOnlyList<QuoteSummaryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

// ── Sales Method queries ──────────────────────────────────────────────────────

[Permission("SalesMethod:Manage")]
public sealed record ListSalesMethodsQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<SalesMethodSummaryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

// ── Territory queries ─────────────────────────────────────────────────────────

[Permission("SalesTerritory:Read")]
public sealed record ListTerritoriesQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<SalesTerritoryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

// ── Price List queries ────────────────────────────────────────────────────────

[Permission("PriceList:Manage")]
public sealed record ListPriceListsQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<PriceListSummaryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

// ── Query Handlers ────────────────────────────────────────────────────────────

internal sealed class GetPipelineQueryHandler(SalesDbContext db)
    : IRequestHandler<GetPipelineQuery, IReadOnlyList<PipelineEntryDto>>
{
    public async Task<IReadOnlyList<PipelineEntryDto>> Handle(
        GetPipelineQuery query, CancellationToken ct)
    {
        // Raw SQL via Database.SqlQuery sidesteps the EF expression tree and
        // the global query filter entirely — avoids IConvertible / Sanitize
        // crash in EF Core 10 when TenantId VO passes through ValueConverter
        // (v9 rule 5.11). Parameters are injected safely as FormattableString.
        var tenantId = query.TenantId;
        var businessUnitId = query.BusinessUnitId;

        var rows = await db.Database
            .SqlQuery<PipelineRawRow>($"""
                SELECT
                    OpportunityId,
                    AccountId,
                    AccountName,
                    OpportunityName,
                    CurrentStage,
                    EstimatedValue,
                    ProbabilityPercent,
                    CAST(EstimatedValue * ProbabilityPercent / 100.0 AS decimal(18,4)) AS WeightedValue,
                    CAST(CASE WHEN IsWon = 0 AND IsLost = 0 THEN 1 ELSE 0 END AS bit) AS IsOpen,
                    IsWon,
                    IsLost,
                    LastUpdated
                FROM [sales].[SalesPipelineEntries]
                WHERE TenantId       = {tenantId}
                  AND BusinessUnitId = {businessUnitId}
                  AND IsWon  = 0
                  AND IsLost = 0
                ORDER BY CurrentStage, EstimatedValue DESC
                """)
            .ToListAsync(ct);

        return rows
            .Select(r => new PipelineEntryDto(
                r.OpportunityId, r.AccountId, r.AccountName, r.OpportunityName,
                r.CurrentStage, r.EstimatedValue, r.ProbabilityPercent,
                r.WeightedValue, r.IsOpen, r.LastUpdated))
            .ToList()
            .AsReadOnly();
    }

    // Flat projection type for SqlQuery — properties must match SELECT aliases exactly.
    private sealed class PipelineRawRow
    {
        public Guid OpportunityId { get; set; }
        public Guid AccountId { get; set; }
        public string AccountName { get; set; } = null!;
        public string OpportunityName { get; set; } = null!;
        public string CurrentStage { get; set; } = null!;
        public decimal EstimatedValue { get; set; }
        public decimal ProbabilityPercent { get; set; }
        public decimal WeightedValue { get; set; }
        public bool IsOpen { get; set; }
        public bool IsWon { get; set; }
        public bool IsLost { get; set; }
        public DateTimeOffset LastUpdated { get; set; }
    }
}

internal sealed class GetForecastQueryHandler(SalesDbContext db)
    : IRequestHandler<GetForecastQuery, IReadOnlyList<ForecastDto>>
{
    public async Task<IReadOnlyList<ForecastDto>> Handle(
        GetForecastQuery query, CancellationToken ct)
    {
        var tenantId = query.TenantId;
        var businessUnitId = query.BusinessUnitId;

        // Aggregate directly in SQL — no need to load all rows into memory.
        var rows = await db.Database
            .SqlQuery<ForecastRawRow>($"""
                SELECT
                    CurrentStage                                                     AS Stage,
                    COUNT(*)                                                         AS OpportunityCount,
                    SUM(EstimatedValue * ProbabilityPercent / 100.0)                AS TotalWeightedValue
                FROM [sales].[SalesPipelineEntries]
                WHERE TenantId       = {tenantId}
                  AND BusinessUnitId = {businessUnitId}
                  AND IsWon  = 0
                  AND IsLost = 0
                GROUP BY CurrentStage
                ORDER BY CurrentStage
                """)
            .ToListAsync(ct);

        return rows
            .Select(r => new ForecastDto(r.Stage, r.TotalWeightedValue, r.TotalWeightedValue, r.OpportunityCount))
            .ToList()
            .AsReadOnly();
    }

    private sealed class ForecastRawRow
    {
        public string Stage { get; set; } = null!;
        public int OpportunityCount { get; set; }
        public decimal TotalWeightedValue { get; set; }
    }
}

internal sealed class ListQuotesByOpportunityHandler(
    IQuoteRepository quoteRepository)
    : IRequestHandler<ListQuotesByOpportunityQuery, IReadOnlyList<QuoteSummaryDto>>
{
    public async Task<IReadOnlyList<QuoteSummaryDto>> Handle(
        ListQuotesByOpportunityQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var quotes = await quoteRepository.FindByOpportunityAsync(
            query.OpportunityId, tenantId, ct);

        return quotes
            .Select(q => new QuoteSummaryDto(
                q.Id.Value, q.QuoteNumber, q.Status.ToString(), q.TotalAmount, q.ValidUntil))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListQuotesByBusinessUnitHandler(
    IQuoteRepository quoteRepository)
    : IRequestHandler<ListQuotesByBusinessUnitQuery, IReadOnlyList<QuoteSummaryDto>>
{
    public async Task<IReadOnlyList<QuoteSummaryDto>> Handle(
        ListQuotesByBusinessUnitQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        var quotes = query.OpportunityId.HasValue
            ? await quoteRepository.FindByOpportunityAsync(query.OpportunityId.Value, tenantId, ct)
            : await quoteRepository.FindByBusinessUnitAsync(query.BusinessUnitId, tenantId, ct);

        return quotes
            .Select(q => new QuoteSummaryDto(
                q.Id.Value, q.QuoteNumber, q.Status.ToString(), q.TotalAmount, q.ValidUntil))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListSalesMethodsQueryHandler(
    ISalesMethodRepository salesMethodRepository)
    : IRequestHandler<ListSalesMethodsQuery, IReadOnlyList<SalesMethodSummaryDto>>
{
    public async Task<IReadOnlyList<SalesMethodSummaryDto>> Handle(
        ListSalesMethodsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var methods = await salesMethodRepository.FindByBusinessUnitAsync(
            query.BusinessUnitId, tenantId, ct);

        return methods
            .Select(m => new SalesMethodSummaryDto(
                m.Id.Value, m.Name, m.IsActive, m.Stages.Count()))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListTerritoriesQueryHandler(
    ISalesTerritoryRepository salesTerritoryRepository)
    : IRequestHandler<ListTerritoriesQuery, IReadOnlyList<SalesTerritoryDto>>
{
    public async Task<IReadOnlyList<SalesTerritoryDto>> Handle(
        ListTerritoriesQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var territories = await salesTerritoryRepository.FindByBusinessUnitAsync(
            query.BusinessUnitId, tenantId, ct);

        return territories
            .Select(t => new SalesTerritoryDto(
                t.Id.Value, t.Name, t.Type.ToString(), t.Scope, t.IsActive,
                t.Representatives.Count()))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListPriceListsQueryHandler(
    IPriceListRepository priceListRepository)
    : IRequestHandler<ListPriceListsQuery, IReadOnlyList<PriceListSummaryDto>>
{
    public async Task<IReadOnlyList<PriceListSummaryDto>> Handle(
        ListPriceListsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var lists = await priceListRepository.FindActiveByBusinessUnitAsync(
            query.BusinessUnitId, tenantId, ct);

        return lists
            .Select(p => new PriceListSummaryDto(
                p.Id.Value, p.Name, p.Version, p.EffectiveFrom, p.EffectiveTo,
                p.IsActive, p.Items.Count()))
            .ToList()
            .AsReadOnly();
    }
}