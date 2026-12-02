using IESEnterprise.AiOrchestration.Domain.Aggregates;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.AiOrchestration.Domain.Ports.Repositories;

public interface IAiWorkflowRunRepository
{
    Task AddAsync(AiWorkflowRun run, string tenantSlug, CancellationToken ct = default);

    Task<AiWorkflowRun?> FindByIdAsync(
        AiWorkflowRunId id, TenantId tenantId, string tenantSlug, CancellationToken ct = default);

    Task UpdateAsync(AiWorkflowRun run, string tenantSlug, CancellationToken ct = default);

    Task<IReadOnlyList<AiWorkflowRun>> GetPendingApprovalsForUserAsync(
        Guid requestedByUserId, TenantId tenantId, string tenantSlug, CancellationToken ct = default);

    Task<IReadOnlyList<AiWorkflowRunSummaryRow>> GetPendingApprovalSummariesForUserAsync(
        Guid requestedByUserId, TenantId tenantId, string tenantSlug, CancellationToken ct = default);

    /// <summary>
    /// P2-02: Runs still in Executing whose approval is older than <paramref name="olderThan"/>.
    /// Used by the reaper; ApprovedAt is the best available clock until ExecutionStartedAt exists.
    /// </summary>
    Task<IReadOnlyList<AiWorkflowRun>> FindStuckExecutingAsync(
        TenantId tenantId, string tenantSlug, DateTimeOffset olderThan, CancellationToken ct = default);
}

public sealed record AiWorkflowRunSummaryRow(Guid RunId, string Goal, string Status, DateTimeOffset CreatedAt, int StepCount);
