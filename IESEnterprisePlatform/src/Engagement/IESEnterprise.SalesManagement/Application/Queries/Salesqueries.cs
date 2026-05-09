using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MediatR;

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

// ── Queries ───────────────────────────────────────────────────────────────────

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

[Permission("Quote:Read")]
public sealed record ListQuotesByOpportunityQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid OpportunityId) : IQuery<IReadOnlyList<QuoteSummaryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

// ── Query Handlers ────────────────────────────────────────────────────────────

internal sealed class GetPipelineQueryHandler(
    ISalesPipelineRepository pipelineRepository) : IRequestHandler<GetPipelineQuery, IReadOnlyList<PipelineEntryDto>>
{
    public async Task<IReadOnlyList<PipelineEntryDto>> Handle(GetPipelineQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var entries  = await pipelineRepository.FindOpenByBusinessUnitAsync(query.BusinessUnitId, tenantId, ct);

        return entries
            .Select(e => new PipelineEntryDto(
                e.OpportunityId,
                e.AccountId,
                e.AccountName,
                e.OpportunityName,
                e.CurrentStage,
                e.EstimatedValue,
                e.ProbabilityPercent,
                e.WeightedValue,
                e.IsOpen,
                e.LastUpdated))
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class GetForecastQueryHandler(
    ISalesPipelineRepository pipelineRepository) : IRequestHandler<GetForecastQuery, IReadOnlyList<ForecastDto>>
{
    public async Task<IReadOnlyList<ForecastDto>> Handle(GetForecastQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var entries  = await pipelineRepository.FindOpenByBusinessUnitAsync(query.BusinessUnitId, tenantId, ct);

        return entries
            .GroupBy(e => e.CurrentStage)
            .Select(g => new ForecastDto(
                g.Key,
                g.Sum(e => e.EstimatedValue),
                g.Sum(e => e.WeightedValue),
                g.Count()))
            .OrderBy(f => f.Stage)
            .ToList()
            .AsReadOnly();
    }
}

internal sealed class ListQuotesByOpportunityHandler(
    IQuoteRepository quoteRepository) : IRequestHandler<ListQuotesByOpportunityQuery, IReadOnlyList<QuoteSummaryDto>>
{
    public async Task<IReadOnlyList<QuoteSummaryDto>> Handle(ListQuotesByOpportunityQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var quotes   = await quoteRepository.FindByOpportunityAsync(query.OpportunityId, tenantId, ct);

        return quotes
            .Select(q => new QuoteSummaryDto(
                q.Id.Value,
                q.QuoteNumber,
                q.Status.ToString(),
                q.TotalAmount,
                q.ValidUntil))
            .ToList()
            .AsReadOnly();
    }
}
