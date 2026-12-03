using IESEnterprise.AiOrchestration.Application.Ports;
using IESEnterprise.AiOrchestration.Application.Services;
using IESEnterprise.AiOrchestration.Domain.Aggregates;
using IESEnterprise.AiOrchestration.Domain.Exceptions;
using IESEnterprise.AiOrchestration.Domain.Ports.Repositories;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.AiOrchestration.Application.Commands;

// ── CreateAiWorkflowDraftCommand ──────────────────────────────────────────

[Permission("AiWorkflow:Create")]
public sealed record CreateAiWorkflowDraftCommand(
    Guid TenantId, string TenantSlug, Guid BusinessUnitId, Guid RequestedByUserId,
    IReadOnlyList<string> RequestedByUserRoles, string? BearerToken, string Goal)
    : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateAiWorkflowDraftHandler(
    IAiWorkflowRunRepository runRepository,
    GoalToWorkflowFeature feature,
    IRunCredentialProtector credentialProtector) : ICommandHandler<CreateAiWorkflowDraftCommand, Guid>
{
    public async Task<Guid> Handle(CreateAiWorkflowDraftCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        // P1-02: the token is stored encrypted and time-limited, never as plaintext. The plaintext copy on the
        // command is only used for this request's own AI call below and is not persisted.
        var storedCredential = string.IsNullOrWhiteSpace(command.BearerToken)
            ? null
            : credentialProtector.Protect(command.BearerToken);
        var run = AiWorkflowRun.CreateDraft(tenantId, command.BusinessUnitId, command.RequestedByUserId, command.Goal, storedCredential);

        var allowedNames = AiToolScopeResolver.Resolve(
            command.RequestedByUserRoles, McpToolCatalog.All.Select(t => t.Name));
        var allowedTools = McpToolCatalog.All.Where(t => allowedNames.Contains(t.Name)).ToList();

        if (allowedTools.Count == 0)
        {
            run.RecordDroppedStepWarning("No tools are available to your role — a workflow could not be drafted.");
            await runRepository.AddAsync(run, command.TenantSlug, ct);
            return run.Id.Value;
        }

        var featureCtx = new AiFeatureContext(
            command.TenantId, command.BusinessUnitId, command.RequestedByUserId,
            command.BearerToken, PreferredProvider: null);

        var result = await feature.RunAsync(new GoalToWorkflowInput(command.Goal, allowedTools), featureCtx, ct);

        if (!result.Succeeded || result.Value is null)
        {
            run.RecordDroppedStepWarning($"Workflow drafting failed ({result.ModelUsed}): {result.Error ?? "unknown error"}");
            await runRepository.AddAsync(run, command.TenantSlug, ct);
            return run.Id.Value;
        }

        // SECOND, independent re-validation (AG3 constraint) — not trusting
        // the feature's own parse-time filter alone.
        foreach (var step in result.Value.Steps)
        {
            if (allowedNames.Contains(step.ToolName))
                run.AddStep(step.SequenceOrder, step.ToolName, step.ArgsJson, step.Rationale);
            else
                run.RecordDroppedStepWarning($"Proposed step '{step.ToolName}' was removed: insufficient permission for this tool.");
        }

        await runRepository.AddAsync(run, command.TenantSlug, ct);
        return run.Id.Value;
    }
}

// ── ApproveAiWorkflowRunCommand ───────────────────────────────────────────

[Permission("AiWorkflow:Approve")]
public sealed record ApproveAiWorkflowRunCommand(
    Guid TenantId, string TenantSlug, Guid BusinessUnitId, Guid RunId,
    Guid ApprovedByUserId, IReadOnlyList<string> ApprovedByUserRoles)
    : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ApproveAiWorkflowRunHandler(
    IAiWorkflowRunRepository runRepository) : ICommandHandler<ApproveAiWorkflowRunCommand>
{
    public async Task<Unit> Handle(ApproveAiWorkflowRunCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var run = await runRepository.FindByIdAsync(new AiWorkflowRunId(command.RunId), tenantId, command.TenantSlug, ct)
            ?? throw new AiOrchestrationDomainException($"AiWorkflowRun '{command.RunId}' not found.");

        // AG3 constraint: re-validate against CURRENT scope at approval time,
        // not just draft time. Design choice: reject the whole approval
        // rather than silently drop a step post-draft — AiWorkflowRun has no
        // mechanism for removing a step after it's been added, and silently
        // executing fewer steps than the approver saw would be worse than
        // making them re-draft.
        var currentAllowed = AiToolScopeResolver.Resolve(
            command.ApprovedByUserRoles, McpToolCatalog.All.Select(t => t.Name));

        var newlyOutOfScope = run.Steps.Where(s => !currentAllowed.Contains(s.ToolName)).ToList();
        if (newlyOutOfScope.Count > 0)
        {
            throw new AiOrchestrationDomainException(
                $"Cannot approve — {newlyOutOfScope.Count} step(s) require permissions the approver no longer has: " +
                $"{string.Join(", ", newlyOutOfScope.Select(s => s.ToolName))}. Reject and re-draft instead.");
        }

        run.Approve(command.ApprovedByUserId);
        await runRepository.UpdateAsync(run, command.TenantSlug, ct);
        return Unit.Value;
    }
}

// ── RejectAiWorkflowRunCommand ────────────────────────────────────────────

[Permission("AiWorkflow:Reject")]
public sealed record RejectAiWorkflowRunCommand(
    Guid TenantId, string TenantSlug, Guid BusinessUnitId, Guid RunId, string Reason)
    : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class RejectAiWorkflowRunHandler(
    IAiWorkflowRunRepository runRepository) : ICommandHandler<RejectAiWorkflowRunCommand>
{
    public async Task<Unit> Handle(RejectAiWorkflowRunCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var run = await runRepository.FindByIdAsync(new AiWorkflowRunId(command.RunId), tenantId, command.TenantSlug, ct)
            ?? throw new AiOrchestrationDomainException($"AiWorkflowRun '{command.RunId}' not found.");

        run.Reject(command.Reason);
        await runRepository.UpdateAsync(run, command.TenantSlug, ct);
        return Unit.Value;
    }
}