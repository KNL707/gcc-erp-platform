using IESEnterprise.AiOrchestration.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.AiOrchestration.Application.Queries;

public sealed record AiWorkflowStepDto(
    int SequenceOrder,
    string ToolName,
    string ArgsJson,
    string Rationale,
    string Status);

public sealed record AiWorkflowRunDto(
    Guid RunId,
    string Goal,
    string Status,
    Guid RequestedByUserId,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string> DroppedStepWarnings,
    IReadOnlyList<AiWorkflowStepDto> Steps,
    Guid BusinessUnitId = default,
    Guid? ApprovedByUserId = null,
    DateTimeOffset? ApprovedAt = null,
    DateTimeOffset? CompletedAt = null,
    string? RejectionReason = null,
    string? FailureReason = null);

public sealed record GetAiWorkflowRunQuery(Guid TenantId, string TenantSlug, Guid RunId) : IRequest<AiWorkflowRunDto?>;
public sealed record AiWorkflowRunSummaryDto(Guid RunId, string Goal, string Status, DateTimeOffset CreatedAt, int StepCount);
public sealed record ListAiWorkflowRunsForUserQuery(Guid TenantId, string TenantSlug, Guid RequestedByUserId) : IRequest<IReadOnlyList<AiWorkflowRunSummaryDto>>;


internal sealed class GetAiWorkflowRunHandler(IAiWorkflowRunRepository runRepository)
    : IRequestHandler<GetAiWorkflowRunQuery, AiWorkflowRunDto?>
{
    public async Task<AiWorkflowRunDto?> Handle(GetAiWorkflowRunQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var run = await runRepository.FindByIdAsync(
            new Domain.Aggregates.AiWorkflowRunId(query.RunId), tenantId, query.TenantSlug, ct);

        if (run is null) return null;

        return new AiWorkflowRunDto(
            run.Id.Value,
            run.Goal,
            run.Status.ToString(),
            run.RequestedByUserId,
            run.CreatedAt,
            run.DroppedStepWarnings,
            run.Steps.Select(s => new AiWorkflowStepDto(
                s.SequenceOrder, s.ToolName, s.ArgsJson, s.Rationale, s.Status.ToString())).ToList(),
            run.BusinessUnitId,
            run.ApprovedByUserId,
            run.ApprovedAt,
            run.CompletedAt,
            run.RejectionReason,
            run.FailureReason);
    }
}

internal sealed class ListAiWorkflowRunsForUserHandler(IAiWorkflowRunRepository runRepository)
    : IRequestHandler<ListAiWorkflowRunsForUserQuery, IReadOnlyList<AiWorkflowRunSummaryDto>>
{
    public async Task<IReadOnlyList<AiWorkflowRunSummaryDto>> Handle(ListAiWorkflowRunsForUserQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        // Reuses GetPendingApprovalsForUserAsync — confirmed real (AG2/AG3),
        // but note it filters to Status == Draft only. FLAGGED: this means
        // Approved/Executing/Completed/Failed/Rejected runs never show on this
        // list — acceptable for a first pass (Draft is what needs review) but
        // a real "workflow history" screen needs a broader repository method
        // this session doesn't have. Not silently expanding scope to add one.
        var rows = await runRepository.GetPendingApprovalSummariesForUserAsync(query.RequestedByUserId, tenantId, query.TenantSlug, ct);
                return rows.Select(r => new AiWorkflowRunSummaryDto(r.RunId, r.Goal, r.Status, r.CreatedAt, r.StepCount)).ToList();
    }
}
