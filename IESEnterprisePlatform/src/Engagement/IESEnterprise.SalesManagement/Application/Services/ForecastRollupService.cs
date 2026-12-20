using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Services;

public sealed record ForecastRollupDto(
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
    IReadOnlyList<ForecastStageLineDto> ByStage,
    string Explanation);

public sealed record ForecastStageLineDto(
    string Stage,
    int Count,
    decimal EstimatedTotal,
    decimal WeightedTotal,
    decimal ProbabilityPercentUsed);

/// <summary>
/// SLS-21c — explainable rollup from SalesPipelineEntries + StageProbabilitySettings
/// + ForecastAdjustments. Optional FX via reporting currency (1.0 if rate missing).
/// </summary>
public sealed class ForecastRollupService(SalesDbContext db)
{
    public async Task<ForecastRollupDto> BuildAsync(
        Guid tenantId,
        Guid businessUnitId,
        DateOnly periodStart,
        DateOnly periodEnd,
        string? reportingCurrency = null,
        bool persist = false,
        CancellationToken ct = default)
    {
        var tid = new TenantId(tenantId);

        var fiscal = await db.Set<TenantFiscalSettings>()
            .FirstOrDefaultAsync(s => EF.Property<TenantId>(s, "TenantId") == tid, ct);
        var ccy = (reportingCurrency ?? fiscal?.ReportingCurrency ?? "AED").ToUpperInvariant();

        var probs = await db.Set<StageProbabilitySetting>()
            .Where(s => EF.Property<TenantId>(s, "TenantId") == tid
                     && (s.BusinessUnitId == null || s.BusinessUnitId == businessUnitId))
            .ToListAsync(ct);
        // BU-specific overrides tenant-wide
        var probMap = probs
            .GroupBy(p => p.StageName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(x => x.BusinessUnitId.HasValue).First().Probability * 100m,
                StringComparer.OrdinalIgnoreCase);

        var entries = await db.Set<SalesPipelineEntry>()
            .Where(e => EF.Property<TenantId>(e, "TenantId") == tid
                     && e.BusinessUnitId == businessUnitId)
            .ToListAsync(ct);

        var stageLines = new List<ForecastStageLineDto>();
        decimal pipeline = 0, bestCase = 0, committed = 0, closedWon = 0;

        foreach (var group in entries.GroupBy(e => e.CurrentStage, StringComparer.OrdinalIgnoreCase))
        {
            var stage = group.Key;
            var probPct = probMap.TryGetValue(stage, out var p)
                ? p
                : PipelineReconcileService.DefaultProbabilityForStage(stage);

            var open = group.Where(e => e.IsOpen).ToList();
            var won = group.Where(e => e.IsWon).ToList();

            var est = open.Sum(e => e.EstimatedValue);
            var weighted = open.Sum(e => e.EstimatedValue * (probPct / 100m));
            stageLines.Add(new ForecastStageLineDto(stage, open.Count, est, weighted, probPct));

            pipeline += weighted;
            if (probPct >= 40m)
                bestCase += weighted;
            if (probPct >= 70m)
                committed += weighted;
            closedWon += won.Sum(e => e.EstimatedValue);
        }

        // Optional FX: if rates exist for entry currency — entries currently have no currency; use 1.0
        // Future: multiply by ExchangeRate when CurrencyCode is on pipeline entry.

        Guid? forecastId = null;
        decimal adjPipe = 0, adjBest = 0, adjComm = 0, adjWon = 0;

        if (persist)
        {
            var forecast = SalesForecast.Create(
                tid, businessUnitId, periodStart, periodEnd, ccy,
                pipeline, bestCase, committed, closedWon);
            await db.Set<SalesForecast>().AddAsync(forecast, ct);
            await db.SaveChangesAsync(ct);
            forecastId = forecast.Id;
        }
        else
        {
            // Load latest forecast in period for adjustments
            var latest = await db.Set<SalesForecast>()
                .Where(f => EF.Property<TenantId>(f, "TenantId") == tid
                         && f.BusinessUnitId == businessUnitId
                         && f.PeriodStart == periodStart
                         && f.PeriodEnd == periodEnd)
                .OrderByDescending(f => f.GeneratedAt)
                .FirstOrDefaultAsync(ct);
            forecastId = latest?.Id;
        }

        if (forecastId is { } fid)
        {
            var adjs = await db.Set<ForecastAdjustment>()
                .Where(a => EF.Property<TenantId>(a, "TenantId") == tid && a.ForecastId == fid)
                .ToListAsync(ct);
            adjPipe = adjs.Where(a => a.Bucket == "Pipeline").Sum(a => a.DeltaAmount);
            adjBest = adjs.Where(a => a.Bucket == "BestCase").Sum(a => a.DeltaAmount);
            adjComm = adjs.Where(a => a.Bucket == "Committed").Sum(a => a.DeltaAmount);
            adjWon = adjs.Where(a => a.Bucket == "ClosedWon").Sum(a => a.DeltaAmount);
        }

        var explanation =
            $"Projection from SalesPipelineEntries; stage % from StageProbabilitySettings " +
            $"(fallback defaults). BestCase = stages ≥40%; Committed ≥70%. " +
            $"Adjustments applied to forecast {(forecastId?.ToString() ?? "none")}.";

        return new ForecastRollupDto(
            forecastId,
            periodStart,
            periodEnd,
            ccy,
            Math.Round(pipeline, 4),
            Math.Round(bestCase, 4),
            Math.Round(committed, 4),
            Math.Round(closedWon, 4),
            adjPipe, adjBest, adjComm, adjWon,
            Math.Round(pipeline + adjPipe, 4),
            Math.Round(bestCase + adjBest, 4),
            Math.Round(committed + adjComm, 4),
            Math.Round(closedWon + adjWon, 4),
            stageLines.OrderBy(s => s.Stage).ToList(),
            explanation);
    }
}
