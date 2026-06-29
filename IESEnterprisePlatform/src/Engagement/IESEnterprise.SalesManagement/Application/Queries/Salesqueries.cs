using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Queries;

// ── DTOs (match ApiClient.cs shapes exactly) ─────────────────────────────────

public sealed record PipelineEntryDto(
    Guid Id,
    Guid OpportunityId,
    string Stage,
    decimal? EstimatedValue,
    decimal? WeightedValue,
    bool IsOpen,
    bool IsWon,
    bool IsLost);

public sealed record ForecastDto(
    string Stage,
    int OpportunityCount,
    decimal TotalWeightedValue);

public sealed record QuoteSummaryDto(
    Guid Id,
    string QuoteNumber,
    string Status,
    decimal TotalAmount,
    DateTimeOffset CreatedAt);

public sealed record SalesMethodSummaryDto(
    Guid MethodId,
    string Name,
    bool IsActive,
    int StageCount);

public sealed record SalesTerritoryDto(
    Guid TerritoryId,
    string Name,
    string Type,
    bool IsActive,
    int RepCount);

public sealed record PriceListSummaryDto(
    Guid PriceListId,
    string Name,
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

// GetPipelineQueryHandler — injects SalesDbContext directly to use Database.SqlQuery
// which completely bypasses global filters and ValueConverter.Sanitize (v9 rule 5.11).
internal sealed class GetPipelineQueryHandler(SalesDbContext db)
    : IRequestHandler<GetPipelineQuery, IReadOnlyList<PipelineEntryDto>>
{
    public async Task<IReadOnlyList<PipelineEntryDto>> Handle(
        GetPipelineQuery query, CancellationToken ct)
    {
        var tenantId = query.TenantId;
        var businessUnitId = query.BusinessUnitId;

        var rows = await db.Database
            .SqlQuery<PipelineRawRow>($"""
                SELECT
                    Id,
                    OpportunityId,
                    CurrentStage                                                          AS Stage,
                    EstimatedValue,
                    CAST(EstimatedValue * ProbabilityPercent / 100.0 AS decimal(18,4))   AS WeightedValue,
                    CAST(CASE WHEN IsWon = 0 AND IsLost = 0 THEN 1 ELSE 0 END AS bit)   AS IsOpen,
                    IsWon,
                    IsLost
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
                r.Id, r.OpportunityId, r.Stage,
                r.EstimatedValue, r.WeightedValue,
                r.IsOpen, r.IsWon, r.IsLost))
            .ToList()
            .AsReadOnly();
    }

    private sealed class PipelineRawRow
    {
        public Guid Id { get; set; }
        public Guid OpportunityId { get; set; }
        public string Stage { get; set; } = null!;
        public decimal? EstimatedValue { get; set; }
        public decimal? WeightedValue { get; set; }
        public bool IsOpen { get; set; }
        public bool IsWon { get; set; }
        public bool IsLost { get; set; }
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

        var rows = await db.Database
            .SqlQuery<ForecastRawRow>($"""
                SELECT
                    CurrentStage                                          AS Stage,
                    COUNT(*)                                              AS OpportunityCount,
                    CAST(SUM(EstimatedValue * ProbabilityPercent / 100.0)
                         AS decimal(18,4))                                AS TotalWeightedValue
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
            .Select(r => new ForecastDto(r.Stage, r.OpportunityCount, r.TotalWeightedValue))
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

internal sealed class ListQuotesByOpportunityHandler(IQuoteRepository quoteRepository)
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
                q.Id.Value, q.QuoteNumber, q.Status.ToString(),
                q.TotalAmount, DateTimeOffset.UtcNow))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListQuotesByBusinessUnitHandler(IQuoteRepository quoteRepository)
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
                q.Id.Value, q.QuoteNumber, q.Status.ToString(),
                q.TotalAmount, DateTimeOffset.UtcNow))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListSalesMethodsQueryHandler(ISalesMethodRepository salesMethodRepository)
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

internal sealed class ListTerritoriesQueryHandler(ISalesTerritoryRepository salesTerritoryRepository)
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
                t.Id.Value, t.Name, t.Type.ToString(),
                t.IsActive, t.Representatives.Count()))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListPriceListsQueryHandler(IPriceListRepository priceListRepository)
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
                p.Id.Value, p.Name, p.IsActive, p.Items.Count()))
            .ToList()
            .AsReadOnly();
    }
}