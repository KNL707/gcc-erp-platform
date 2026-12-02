using IESEnterprise.AiOrchestration.Domain.DomainEvents;
using IESEnterprise.AiOrchestration.Domain.Exceptions;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.AiOrchestration.Domain.Aggregates;

public sealed record AiWorkflowRunId(Guid Value)
{
    public static AiWorkflowRunId New() => new(Guid.NewGuid());
}

public sealed record AiWorkflowStepId(Guid Value)
{
    public static AiWorkflowStepId New() => new(Guid.NewGuid());
}

public enum AiWorkflowRunStatus { Draft = 1, Approved = 2, Executing = 3, Completed = 4, Failed = 5, Rejected = 6 }
public enum AiWorkflowStepStatus { Pending = 1, Succeeded = 2, Failed = 3, Skipped = 4 }

/// <summary>
/// A single AI-orchestrated multi-step action: a natural-language Goal,
/// broken into an ordered sequence of tool calls (AiWorkflowStep), drafted
/// by the model, requiring explicit human batch-approval before any step
/// executes. Independent of CRM/Sales/Campaign by design — references tool
/// calls only by name/JSON args. Mirrors the AuditLog precedent (v13).
///
/// NOT unattended execution — Approve() is a human action; MarkExecuting()
/// only ever follows a real Approve() call (ground rule 5).
/// </summary>
public sealed class AiWorkflowRun : AggregateRoot<AiWorkflowRunId>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public Guid RequestedByUserId { get; private set; }
    public string Goal { get; private set; } = null!;
    public AiWorkflowRunStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid? ApprovedByUserId { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public string? RejectionReason { get; private set; }
    public string? FailureReason { get; private set; }
    public string? RequesterBearerToken { get; private set; }

    private readonly List<string> _droppedStepWarnings = [];

    private readonly List<AiWorkflowStep> _steps = [];
    public IReadOnlyList<AiWorkflowStep> Steps => _steps.AsReadOnly();

    /// <summary>Human-readable notes for proposed steps AG3 dropped for insufficient permission — never silent.</summary>
    public IReadOnlyList<string> DroppedStepWarnings => _droppedStepWarnings.AsReadOnly();

    private AiWorkflowRun() : base(new AiWorkflowRunId(Guid.NewGuid())) { }

    private AiWorkflowRun(
        AiWorkflowRunId id, TenantId tenantId, Guid businessUnitId,
        Guid requestedByUserId, string goal) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        RequestedByUserId = requestedByUserId;
        Goal = goal;
        Status = AiWorkflowRunStatus.Draft;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public static AiWorkflowRun CreateDraft(
        TenantId tenantId, Guid businessUnitId, Guid requestedByUserId, string goal, string? requesterBearerToken)
    {
        if (string.IsNullOrWhiteSpace(goal))
            throw new AiOrchestrationDomainException("AiWorkflowRun.Goal is required.");

        var run = new AiWorkflowRun(AiWorkflowRunId.New(), tenantId, businessUnitId, requestedByUserId, goal.Trim());
        run.RequesterBearerToken = requesterBearerToken;
        return run;
        // No domain event on Draft — nothing worth auditing until a human acts on it.
    }

    /// <summary>Adds a drafted step. Only valid while Draft.</summary>
    public AiWorkflowStep AddStep(int sequenceOrder, string toolName, string argsJson, string rationale)
    {
        if (Status != AiWorkflowRunStatus.Draft)
            throw new AiOrchestrationDomainException($"Cannot add a step to run '{Id}' — status is '{Status}', not Draft.");
        if (string.IsNullOrWhiteSpace(toolName))
            throw new AiOrchestrationDomainException("AiWorkflowStep.ToolName is required.");

        var step = AiWorkflowStep.Create(AiWorkflowStepId.New(), sequenceOrder, toolName, argsJson, rationale);
        _steps.Add(step);
        return step;
    }

    /// <summary>Records a proposed step AG3's handler dropped for lacking permission. Draft-only.</summary>
    public void RecordDroppedStepWarning(string warning)
    {
        if (Status != AiWorkflowRunStatus.Draft)
            throw new AiOrchestrationDomainException($"Cannot record a dropped-step warning on run '{Id}' — status is '{Status}', not Draft.");
        _droppedStepWarnings.Add(warning);
    }

    /// <summary>Human batch-approval — the ONLY way a run may transition toward execution.</summary>
    public void Approve(Guid approvedByUserId)
    {
        if (Status != AiWorkflowRunStatus.Draft)
            throw new AiOrchestrationDomainException($"Cannot approve run '{Id}' — status is '{Status}', not Draft.");
        if (_steps.Count == 0)
            throw new AiOrchestrationDomainException($"Cannot approve run '{Id}' — it has no steps.");
        if (approvedByUserId == Guid.Empty)
            throw new AiOrchestrationDomainException($"Cannot approve run '{Id}' — the approver identity is missing.");
        // Separation of duties (applies to every run): the person who asked for the work cannot sign it off.
        if (approvedByUserId == RequestedByUserId)
            throw new AiOrchestrationDomainException(
                $"Cannot approve run '{Id}' — the approver must be a different person than the requester.");

        Status = AiWorkflowRunStatus.Approved;
        ApprovedByUserId = approvedByUserId;
        ApprovedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new AiWorkflowRunApproved(Id.Value, TenantId.Value, BusinessUnitId, approvedByUserId, DateTimeOffset.UtcNow));
    }

    public void Reject(string reason)
    {
        if (Status != AiWorkflowRunStatus.Draft)
            throw new AiOrchestrationDomainException($"Cannot reject run '{Id}' — status is '{Status}', not Draft.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new AiOrchestrationDomainException("A rejection reason is required.");

        Status = AiWorkflowRunStatus.Rejected;
        RejectionReason = reason.Trim();
        RequesterBearerToken = null; // P1-02: never keep a live credential on a run that can no longer execute
    }

    /// <summary>Called only by the AG5 execution consumer after a real Approve(). Never a direct entry point.</summary>
    public void MarkExecuting()
    {
        if (Status != AiWorkflowRunStatus.Approved)
            throw new AiOrchestrationDomainException($"Cannot start executing run '{Id}' — status is '{Status}', not Approved.");
        Status = AiWorkflowRunStatus.Executing;
    }

    public void MarkCompleted()
    {
        if (Status != AiWorkflowRunStatus.Executing)
            throw new AiOrchestrationDomainException($"Cannot complete run '{Id}' — status is '{Status}', not Executing.");
        Status = AiWorkflowRunStatus.Completed;
        CompletedAt = DateTimeOffset.UtcNow;
        RequesterBearerToken = null; // P1-02
        RaiseDomainEvent(new AiWorkflowRunCompleted(Id.Value, TenantId.Value, BusinessUnitId, DateTimeOffset.UtcNow));
    }

    public void MarkFailed(string reason)
    {
        if (Status != AiWorkflowRunStatus.Executing)
            throw new AiOrchestrationDomainException($"Cannot fail run '{Id}' — status is '{Status}', not Executing.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new AiOrchestrationDomainException("A failure reason is required.");

        Status = AiWorkflowRunStatus.Failed;
        FailureReason = reason.Trim();
        CompletedAt = DateTimeOffset.UtcNow;
        RequesterBearerToken = null; // P1-02
        RaiseDomainEvent(new AiWorkflowRunFailed(Id.Value, TenantId.Value, BusinessUnitId, reason, DateTimeOffset.UtcNow));
    }
}

/// <summary>
/// A single tool call within an AiWorkflowRun. Owned by AiWorkflowRun — NOT
/// its own aggregate root; steps only change as part of their parent run.
/// ToolName/ArgsJson are opaque to this bounded context by design.
/// </summary>
public sealed class AiWorkflowStep : Entity<AiWorkflowStepId>
{
    public int SequenceOrder { get; private set; }
    public string ToolName { get; private set; } = null!;
    public string ArgsJson { get; private set; } = null!;
    public string Rationale { get; private set; } = null!;
    public AiWorkflowStepStatus Status { get; private set; }
    public string? ResultJson { get; private set; }
    public string? ErrorMessage { get; private set; }

    private AiWorkflowStep() : base(new AiWorkflowStepId(Guid.NewGuid())) { }

    private AiWorkflowStep(
        AiWorkflowStepId id, int sequenceOrder, string toolName, string argsJson, string rationale) : base(id)
    {
        SequenceOrder = sequenceOrder;
        ToolName = toolName;
        ArgsJson = argsJson;
        Rationale = rationale;
        Status = AiWorkflowStepStatus.Pending;
    }

    internal static AiWorkflowStep Create(
        AiWorkflowStepId id, int sequenceOrder, string toolName, string argsJson, string rationale) =>
        new(id, sequenceOrder, toolName.Trim(), argsJson, rationale?.Trim() ?? string.Empty);

    /// <summary>Called by the AG5 execution consumer only.</summary>
    public void MarkSucceeded(string? resultJson) { Status = AiWorkflowStepStatus.Succeeded; ResultJson = resultJson; }
    public void MarkFailed(string errorMessage) { Status = AiWorkflowStepStatus.Failed; ErrorMessage = errorMessage; }
    public void MarkSkipped() => Status = AiWorkflowStepStatus.Skipped;
}