using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.AiOrchestration.Domain.DomainEvents;

public sealed record AiWorkflowRunApproved(
    Guid AiWorkflowRunId, Guid TenantId, Guid BusinessUnitId,
    Guid ApprovedByUserId, DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;

public sealed record AiWorkflowRunCompleted(
    Guid AiWorkflowRunId, Guid TenantId, Guid BusinessUnitId,
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;

public sealed record AiWorkflowRunFailed(
    Guid AiWorkflowRunId, Guid TenantId, Guid BusinessUnitId,
    string Reason, DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;