using IESEnterprise.Platform.SharedKernel;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;

namespace IESEnterprise.SalesManagement.Application.Queries;

// ─── DTOs ─────────────────────────────────────────────────────────────────────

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
    DateTimeOffset LastUpdated
);

public sealed record ForecastDto(
    string Stage,
    decimal TotalEstimatedValue,
    decimal TotalWeightedValue,
    int OpportunityCount
);

public sealed record QuoteSummaryDto(
    Guid QuoteId,
    string QuoteNumber,
    string Status,
    decimal TotalAmount,
    DateOnly ValidUntil
);

// ─── Queries ──────────────────────────────────────────────────────────────────

[Permission("SalesTerritory:Read")]
public sealed record GetPipelineQuery(Guid BusinessUnitId) : IQuery<IReadOnlyList<PipelineEntryDto>>;

[Permission("SalesTerritory:Read")]
public sealed record GetForecastQuery(Guid BusinessUnitId) : IQuery<IReadOnlyList<ForecastDto>>;

[Permission("Quote:Read")]
public sealed record ListQuotesByOpportunityQuery(Guid OpportunityId) : IQuery<IReadOnlyList<QuoteSummaryDto>>;

// ─── Query Handlers ───────────────────────────────────────────────────────────

internal sealed class GetPipelineQueryHandler(ISalesPipelineRepository repo)
    : IQueryHandler<GetPipelineQuery, IReadOnlyList<PipelineEntryDto>>
{
    public async Task<IReadOnlyList<PipelineEntryDto>> Handle(GetPipelineQuery query, CancellationToken ct)
    {
        var entries = await repo.GetOpenByBusinessUnitAsync(query.BusinessUnitId, ct);
        return entries.Select(e => new PipelineEntryDto(
            e.OpportunityId,
            e.AccountId,
            e.AccountName,
            e.OpportunityName,
            e.CurrentStage,
            e.EstimatedValue,
            e.ProbabilityPercent,
            e.WeightedValue,
            e.IsOpen,
            e.LastUpdated
        )).ToList().AsReadOnly();
    }
}

internal sealed class GetForecastQueryHandler(ISalesPipelineRepository repo)
    : IQueryHandler<GetForecastQuery, IReadOnlyList<ForecastDto>>
{
    public async Task<IReadOnlyList<ForecastDto>> Handle(GetForecastQuery query, CancellationToken ct)
    {
        var entries = await repo.GetOpenByBusinessUnitAsync(query.BusinessUnitId, ct);
        var grouped = entries
            .GroupBy(e => e.CurrentStage)
            .Select(g => new ForecastDto(
                g.Key,
                g.Sum(e => e.EstimatedValue),
                g.Sum(e => e.WeightedValue),
                g.Count()
            ))
            .OrderBy(f => f.Stage)
            .ToList()
            .AsReadOnly();
        return grouped;
    }
}

internal sealed class ListQuotesByOpportunityHandler(IQuoteRepository repo)
    : IQueryHandler<ListQuotesByOpportunityQuery, IReadOnlyList<QuoteSummaryDto>>
{
    public async Task<IReadOnlyList<QuoteSummaryDto>> Handle(ListQuotesByOpportunityQuery query, CancellationToken ct)
    {
        var quotes = await repo.GetByOpportunityAsync(query.OpportunityId, ct);
        return quotes.Select(q => new QuoteSummaryDto(
            q.Id.Value,
            q.QuoteNumber,
            q.Status.ToString(),
            q.TotalAmount,
            q.ValidUntil
        )).ToList().AsReadOnly();
    }
}