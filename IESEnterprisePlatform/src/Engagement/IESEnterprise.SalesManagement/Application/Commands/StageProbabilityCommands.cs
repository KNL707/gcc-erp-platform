using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Commands;

// ── FC-3 SetStageProbability ─────────────────────────────────────────────────

[Permission("Forecast:Configure")]
public sealed record SetStageProbabilityCommand(
    Guid TenantId,
    Guid? BusinessUnitId,
    string Stage,
    decimal ProbabilityPercent,
    bool IsApproved,
    Guid? UpdatedByUserId = null) : ICommand;

internal sealed class SetStageProbabilityHandler(
    IStageProbabilityConfigRepository repository) : ICommandHandler<SetStageProbabilityCommand>
{
    public async Task<Unit> Handle(SetStageProbabilityCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var stage = StageProbabilityConfig.NormalizeStage(command.Stage);

        var existing = await repository.FindAsync(tenantId, command.BusinessUnitId, stage, ct);
        if (existing is null)
        {
            var created = StageProbabilityConfig.Create(
                tenantId,
                command.BusinessUnitId,
                stage,
                command.ProbabilityPercent,
                command.IsApproved,
                command.UpdatedByUserId);
            await repository.AddAsync(created, ct);
        }
        else
        {
            existing.SetProbability(command.ProbabilityPercent, command.IsApproved, command.UpdatedByUserId);
            await repository.UpdateAsync(existing, ct);
        }

        return Unit.Value;
    }
}

// ── FC-3 Recompute open pipeline probabilities ───────────────────────────────
// SqlQuery avoids EF.Property<TenantId> + ValueConverter.Sanitize (rule 5.11).

[Permission("Forecast:Configure")]
public sealed record RecomputeOpenPipelineProbabilitiesCommand(
    Guid TenantId,
    Guid? BusinessUnitId = null) : ICommand<int>;

internal sealed class RecomputeOpenPipelineProbabilitiesHandler(
    SalesDbContext db,
    IStageProbabilityResolver resolver) : IRequestHandler<RecomputeOpenPipelineProbabilitiesCommand, int>
{
    public async Task<int> Handle(RecomputeOpenPipelineProbabilitiesCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        // Load open pipeline keys via SqlQuery — never filter TenantId VO in LINQ.
        List<OpenEntryKey> keys;
        if (command.BusinessUnitId is Guid buFilter)
        {
            keys = await db.Database
                .SqlQuery<OpenEntryKey>($"""
                    SELECT Id, BusinessUnitId, CurrentStage, ProbabilityPercent, EstimatedValue
                    FROM [sales].[SalesPipelineEntries]
                    WHERE TenantId = {command.TenantId}
                      AND BusinessUnitId = {buFilter}
                      AND IsWon = 0 AND IsLost = 0
                    """)
                .ToListAsync(ct);
        }
        else
        {
            keys = await db.Database
                .SqlQuery<OpenEntryKey>($"""
                    SELECT Id, BusinessUnitId, CurrentStage, ProbabilityPercent, EstimatedValue
                    FROM [sales].[SalesPipelineEntries]
                    WHERE TenantId = {command.TenantId}
                      AND IsWon = 0 AND IsLost = 0
                    """)
                .ToListAsync(ct);
        }

        var updated = 0;

        foreach (var key in keys)
        {
            var (pct, _) = await resolver.ResolveAsync(
                tenantId, key.BusinessUnitId, key.CurrentStage, ct);

            if (key.ProbabilityPercent == pct)
                continue;

            // Load tracked entity by PK only (no TenantId filter in LINQ).
            var entryId = new PipelineEntryId(key.Id);
            var entry = await db.PipelineEntries.FirstOrDefaultAsync(x => x.Id == entryId, ct);
            if (entry is null)
                continue;

            entry.UpdateStage(entry.CurrentStage, pct, entry.EstimatedValue);
            updated++;
        }

        if (updated > 0)
            await db.SaveChangesAsync(ct);

        return updated;
    }

    private sealed class OpenEntryKey
    {
        public Guid Id { get; set; }
        public Guid BusinessUnitId { get; set; }
        public string CurrentStage { get; set; } = null!;
        public decimal? ProbabilityPercent { get; set; }
        public decimal? EstimatedValue { get; set; }
    }
}
