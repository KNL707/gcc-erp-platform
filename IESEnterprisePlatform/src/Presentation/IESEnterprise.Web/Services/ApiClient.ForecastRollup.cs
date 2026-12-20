namespace IESEnterprise.Web.Services;

public sealed partial class ApiClient
{
    public Task<ForecastRollupClientDto?> GetForecastRollupAsync(
        Guid tenantId, Guid businessUnitId,
        DateOnly? periodStart = null, DateOnly? periodEnd = null,
        bool persist = false, CancellationToken ct = default)
    {
        var qs = $"tenantId={tenantId}&businessUnitId={businessUnitId}&persistSnapshot={persist}";
        if (periodStart is { } s) qs += $"&periodStart={s:yyyy-MM-dd}";
        if (periodEnd is { } e) qs += $"&periodEnd={e:yyyy-MM-dd}";
        return GetAsync<ForecastRollupClientDto>($"/api/sales/forecast/rollup?{qs}", ct);
    }

    public Task<PipelineReconcileResultDto?> RunPipelineReconcileAsync(
        RunPipelineReconcileRequest request, CancellationToken ct = default) =>
        PostAsync<RunPipelineReconcileRequest, PipelineReconcileResultDto>(
            "/api/sales/pipeline/reconcile", request, ct);
}

public sealed record ForecastRollupClientDto(
    Guid? ForecastId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string CurrencyCode,
    decimal PipelineAmount,
    decimal BestCaseAmount,
    decimal CommittedAmount,
    decimal ClosedWonAmount,
    decimal AdjustmentPipeline,
    decimal AdjustmentBestCase,
    decimal AdjustmentCommitted,
    decimal AdjustmentClosedWon,
    decimal NetPipeline,
    decimal NetBestCase,
    decimal NetCommitted,
    decimal NetClosedWon,
    IReadOnlyList<ForecastStageLineClientDto> ByStage,
    string Explanation);

public sealed record ForecastStageLineClientDto(
    string Stage, int Count, decimal EstimatedTotal, decimal WeightedTotal, decimal ProbabilityPercentUsed);

public sealed record PipelineReconcileResultDto(
    int Scanned, int Inserted, int Updated, int ClosedAligned, int Unchanged, DateTimeOffset RanAt);

public sealed record RunPipelineReconcileRequest(
    Guid TenantId,
    Guid? BusinessUnitId,
    IReadOnlyList<CrmOpportunitySnapshotDto> Opportunities);

public sealed record CrmOpportunitySnapshotDto(
    Guid OpportunityId, Guid TenantId, Guid BusinessUnitId, Guid AccountId,
    string AccountName, string Title, string Status,
    decimal? EstimatedValue, string? Currency, bool IsWon, bool IsLost);
