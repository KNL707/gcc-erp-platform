using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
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
        var tenantGuid = command.TenantId;

        var q = db.PipelineEntries.AsQueryable()
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId
                        && !x.IsWon && !x.IsLost);

        if (command.BusinessUnitId is Guid bu)
            q = q.Where(x => x.BusinessUnitId == bu);

        var entries = await q.ToListAsync(ct);
        var updated = 0;

        foreach (var entry in entries)
        {
            var (pct, _) = await resolver.ResolveAsync(
                tenantId, entry.BusinessUnitId, entry.CurrentStage, ct);

            if (entry.ProbabilityPercent == pct)
                continue;

            entry.UpdateStage(entry.CurrentStage, pct, entry.EstimatedValue);
            updated++;
        }

        if (updated > 0)
            await db.SaveChangesAsync(ct);

        return updated;
    }
}
