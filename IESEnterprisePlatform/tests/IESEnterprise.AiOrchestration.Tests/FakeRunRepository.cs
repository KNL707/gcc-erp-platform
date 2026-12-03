using IESEnterprise.AiOrchestration.Domain.Aggregates;
using IESEnterprise.AiOrchestration.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.AiOrchestration.Tests;

/// <summary>In-memory repository. Snapshots step statuses at every save so tests can prove persistence timing.</summary>
internal sealed class FakeRunRepository : IAiWorkflowRunRepository
{
    private readonly Dictionary<Guid, AiWorkflowRun> _runs = [];
    public int UpdateCount { get; private set; }
    public List<(AiWorkflowRunStatus Run, AiWorkflowStepStatus[] Steps)> Saves { get; } = [];

    public FakeRunRepository(params AiWorkflowRun[] runs) { foreach (var r in runs) _runs[r.Id.Value] = r; }

    public Task AddAsync(AiWorkflowRun run, string tenantSlug, CancellationToken ct = default)
    { _runs[run.Id.Value] = run; return Task.CompletedTask; }

    public Task<AiWorkflowRun?> FindByIdAsync(AiWorkflowRunId id, TenantId tenantId, string tenantSlug, CancellationToken ct = default)
        => Task.FromResult(_runs.GetValueOrDefault(id.Value));

    public Task UpdateAsync(AiWorkflowRun run, string tenantSlug, CancellationToken ct = default)
    {
        UpdateCount++;
        Saves.Add((run.Status, run.Steps.OrderBy(s => s.SequenceOrder).Select(s => s.Status).ToArray()));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AiWorkflowRun>> GetPendingApprovalsForUserAsync(Guid requestedByUserId, TenantId tenantId, string tenantSlug, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<AiWorkflowRun>>([]);

    public Task<IReadOnlyList<AiWorkflowRunSummaryRow>> GetPendingApprovalSummariesForUserAsync(Guid requestedByUserId, TenantId tenantId, string tenantSlug, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<AiWorkflowRunSummaryRow>>([]);

    public Task<IReadOnlyList<AiWorkflowRun>> FindStuckExecutingAsync(TenantId tenantId, string tenantSlug, DateTimeOffset olderThan, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<AiWorkflowRun>>([]);
}
