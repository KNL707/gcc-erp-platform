using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Commands;

/// <summary>
/// FC-2 — repair SalesPipelineEntry from CRM reconcile rows (no cross-schema joins).
/// CRM supplies rows via MediatR query implemented in CRM assembly.
/// </summary>
public sealed record ReconcilePipelineProjectionCommand(
    Guid TenantId,
    Guid? BusinessUnitId = null) : IRequest<PipelineDriftReport>;

public sealed record CrmOpportunityReconcileRow(
    Guid OpportunityId,
    Guid AccountId,
    Guid BusinessUnitId,
    string Title,
    string AccountName,
    string Status,
    decimal EstimatedValue,
    string? Currency,
    DateTimeOffset? ExpectedCloseDate,
    Guid? AssignedToUserId,
    string? AssignedToName,
    DateTimeOffset? ClosedAt,
    decimal? ValueAtClose,
    string? CurrencyAtClose);

/// <summary>Implemented in CRM; Sales only depends on the request type + MediatR.</summary>
public sealed record SystemListOpportunitiesForReconcileQuery(
    Guid TenantId,
    Guid? BusinessUnitId) : IRequest<IReadOnlyList<CrmOpportunityReconcileRow>>;

public sealed record PipelineDriftReport(
    int Compared,
    int Created,
    int Updated,
    int MarkedWon,
    int MarkedLost,
    int Unchanged,
    IReadOnlyList<string> Notes);

internal sealed class ReconcilePipelineProjectionHandler(
    SalesDbContext db,
    IMediator mediator)
    : IRequestHandler<ReconcilePipelineProjectionCommand, PipelineDriftReport>
{
    public async Task<PipelineDriftReport> Handle(
        ReconcilePipelineProjectionCommand cmd, CancellationToken ct)
    {
        var crmRows = await mediator.Send(
            new SystemListOpportunitiesForReconcileQuery(cmd.TenantId, cmd.BusinessUnitId), ct);

        var tenantGuid = cmd.TenantId;
        var entries = await db.PipelineEntries
            .Where(x => EF.Property<Guid>(x, "TenantId") == tenantGuid)
            .ToListAsync(ct);

        if (cmd.BusinessUnitId is Guid bu)
            entries = entries.Where(e => e.BusinessUnitId == bu).ToList();

        var byOpp = entries.ToDictionary(e => e.OpportunityId);
        int created = 0, updated = 0, won = 0, lost = 0, unchanged = 0;
        var notes = new List<string>();

        foreach (var row in crmRows)
        {
            var stage = MapStatusToStage(row.Status);
            var prob = DefaultProbability(stage);
            var isWon = IsWonStatus(row.Status);
            var isLost = IsLostStatus(row.Status);

            if (!byOpp.TryGetValue(row.OpportunityId, out var entry))
            {
                entry = SalesPipelineEntry.CreateFromLeadQualified(
                    new TenantId(cmd.TenantId),
                    row.OpportunityId,
                    row.AccountId,
                    row.BusinessUnitId,
                    row.AccountName,
                    row.Title,
                    row.EstimatedValue);

                entry.ReconcileFromCrm(
                    row.Title, row.AccountName, row.AccountId, row.BusinessUnitId,
                    stage, row.EstimatedValue, prob, row.Currency, row.ExpectedCloseDate,
                    row.AssignedToUserId, row.AssignedToName,
                    isWon, isLost, row.ClosedAt, row.ValueAtClose, row.CurrencyAtClose);

                db.PipelineEntries.Add(entry);
                created++;
                continue;
            }

            var before = entry.LastUpdated;
            entry.ReconcileFromCrm(
                row.Title, row.AccountName, row.AccountId, row.BusinessUnitId,
                stage, row.EstimatedValue, prob, row.Currency, row.ExpectedCloseDate,
                row.AssignedToUserId, row.AssignedToName,
                isWon, isLost, row.ClosedAt, row.ValueAtClose, row.CurrencyAtClose);

            if (entry.LastUpdated != before)
            {
                updated++;
                if (isWon) won++;
                if (isLost) lost++;
            }
            else unchanged++;
        }

        await db.SaveChangesAsync(ct);

        notes.Add($"CRM rows={crmRows.Count}, local={entries.Count}");
        return new PipelineDriftReport(
            crmRows.Count, created, updated, won, lost, unchanged, notes);
    }

    private static string MapStatusToStage(string status) => status switch
    {
        "ClosedWon" or "Won" => "Closed Won",
        "ClosedLost" or "Lost" => "Closed Lost",
        _ => string.IsNullOrWhiteSpace(status) ? "Prospecting" : status
    };

    private static decimal DefaultProbability(string stage) => stage switch
    {
        "Prospecting" => 10m,
        "Qualification" => 20m,
        "Proposal" => 50m,
        "Negotiation" => 75m,
        "Closed Won" => 100m,
        "Closed Lost" => 0m,
        _ => 10m
    };

    private static bool IsWonStatus(string s) =>
        s is "ClosedWon" or "Won" or "Closed Won";

    private static bool IsLostStatus(string s) =>
        s is "ClosedLost" or "Lost" or "Closed Lost";
}
