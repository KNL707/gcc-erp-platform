using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Application.Services;

/// <summary>
/// CRM opportunity row used by reconcile (avoid Sales → CRM project reference).
/// Host/worker fills this from crm.Opportunities or an integration feed.
/// </summary>
public sealed record CrmOpportunitySnapshot(
    Guid OpportunityId,
    Guid TenantId,
    Guid BusinessUnitId,
    Guid AccountId,
    string AccountName,
    string Title,
    string Status,
    decimal? EstimatedValue,
    string? Currency,
    bool IsWon,
    bool IsLost);

public sealed record PipelineReconcileResult(
    int Scanned,
    int Inserted,
    int Updated,
    int ClosedAligned,
    int Unchanged,
    DateTimeOffset RanAt);

/// <summary>
/// SLS-21c — idempotent reconcile of SalesPipelineEntry vs CRM opportunity snapshots.
/// Safe to re-run: keyed by TenantId + OpportunityId.
/// </summary>
public sealed class PipelineReconcileService(
    SalesDbContext db,
    ILogger<PipelineReconcileService> logger)
{
    public async Task<PipelineReconcileResult> ReconcileAsync(
        Guid tenantId,
        Guid? businessUnitId,
        IReadOnlyList<CrmOpportunitySnapshot> crmRows,
        CancellationToken ct = default)
    {
        var tid = new TenantId(tenantId);
        var existing = await db.Set<SalesPipelineEntry>()
            .Where(e => EF.Property<TenantId>(e, "TenantId") == tid
                     && (businessUnitId == null || e.BusinessUnitId == businessUnitId.Value))
            .ToListAsync(ct);

        var byOpp = existing.ToDictionary(e => e.OpportunityId);
        int inserted = 0, updated = 0, closed = 0, unchanged = 0;

        foreach (var row in crmRows.Where(r => r.TenantId == tenantId
            && (businessUnitId == null || r.BusinessUnitId == businessUnitId.Value)))
        {
            if (!byOpp.TryGetValue(row.OpportunityId, out var entry))
            {
                if (row.IsWon || row.IsLost)
                {
                    unchanged++;
                    continue; // no open projection for already-closed never-projected deals
                }

                entry = SalesPipelineEntry.CreateFromLeadQualified(
                    tid,
                    row.OpportunityId,
                    row.AccountId,
                    row.BusinessUnitId,
                    string.IsNullOrWhiteSpace(row.AccountName) ? "(account)" : row.AccountName,
                    row.Title,
                    row.EstimatedValue ?? 0m);

                var prob = DefaultProbabilityForStage(row.Status);
                entry.UpdateStage(row.Status, prob, row.EstimatedValue ?? 0m);
                await db.Set<SalesPipelineEntry>().AddAsync(entry, ct);
                byOpp[row.OpportunityId] = entry;
                inserted++;
                continue;
            }

            if (row.IsWon && !entry.IsWon)
            {
                entry.MarkWon();
                closed++;
                continue;
            }

            if (row.IsLost && !entry.IsLost)
            {
                entry.MarkLost();
                closed++;
                continue;
            }

            if (entry.IsOpen)
            {
                var value = row.EstimatedValue ?? entry.EstimatedValue;
                var stage = string.IsNullOrWhiteSpace(row.Status) ? entry.CurrentStage : row.Status;
                var prob = DefaultProbabilityForStage(stage);
                if (!string.Equals(entry.CurrentStage, stage, StringComparison.OrdinalIgnoreCase)
                    || entry.EstimatedValue != value
                    || entry.ProbabilityPercent != prob)
                {
                    entry.UpdateStage(stage, prob, value);
                    updated++;
                }
                else
                {
                    unchanged++;
                }
            }
            else
            {
                unchanged++;
            }
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation(
            "Pipeline reconcile tenant {TenantId}: scanned={Scanned} inserted={Inserted} updated={Updated} closed={Closed} unchanged={Unchanged}",
            tenantId, crmRows.Count, inserted, updated, closed, unchanged);

        return new PipelineReconcileResult(
            crmRows.Count, inserted, updated, closed, unchanged, DateTimeOffset.UtcNow);
    }

    /// <summary>Fallback when StageProbabilitySettings has no row (21a overrides preferred in rollup).</summary>
    public static decimal DefaultProbabilityForStage(string stage) => stage switch
    {
        "Prospecting" => 5m,
        "Qualification" => 15m,
        "Proposal" => 40m,
        "Negotiation" => 70m,
        "ClosedWon" => 100m,
        "ClosedLost" => 0m,
        _ => 10m
    };
}
