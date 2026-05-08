using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Aggregates;

/// <summary>
/// A multi-step, trigger-driven marketing campaign.
/// Owns the workflow graph definition (steps + transitions) and its own global lifecycle.
///
/// DOES NOT own per-contact execution state — that belongs to <see cref="CampaignEnrollment"/>.
///
/// State machine: Draft → Active → Paused → Active (resume) → Completed
///
/// Invariants:
/// - Name and SegmentId are required.
/// - Steps can only be added while in Draft status.
/// - A workflow must have at least one step before it can be Activated.
/// - Steps are stored in a dictionary (Map) keyed by StepId for O(1) graph traversal.
/// - Transitions reference StepIds that must exist within this aggregate's step collection.
/// - Completing a WorkflowCampaign is an explicit administrative action
///   (individual contacts complete via CampaignEnrollment aggregate).
/// </summary>
public sealed class WorkflowCampaign : AggregateRoot<WorkflowCampaignId>
{
    public TenantId          TenantId        { get; private set; } = null!;
    public Guid              BusinessUnitId  { get; private set; }
    public string            Name            { get; private set; } = null!;
    public string?           Description     { get; private set; }
    public CampaignSegmentId SegmentId       { get; private set; } = null!;
    public WorkflowStatus    Status          { get; private set; }
    public CampaignBudget?   Budget          { get; private set; }
    public DateTimeOffset    CreatedAt       { get; private set; }
    public DateTimeOffset    LastModifiedAt  { get; private set; }

    // Step graph — keyed by StepId for adjacency-list traversal
    private readonly Dictionary<Guid, WorkflowStep> _steps = new();

    /// <summary>
    /// Read-only view of all steps. Traverse the graph via WorkflowStep.Transitions.
    /// </summary>
    public IReadOnlyCollection<WorkflowStep> Steps => _steps.Values;

    // EF Core constructor
    private WorkflowCampaign() : base(new WorkflowCampaignId(Guid.NewGuid())) { }

    private WorkflowCampaign(
        WorkflowCampaignId id,
        TenantId           tenantId,
        Guid               businessUnitId,
        string             name,
        string?            description,
        CampaignSegmentId  segmentId,
        CampaignBudget?    budget) : base(id)
    {
        TenantId       = tenantId;
        BusinessUnitId = businessUnitId;
        Name           = name;
        Description    = description;
        SegmentId      = segmentId;
        Budget         = budget;
        Status         = WorkflowStatus.Draft;
        CreatedAt      = DateTimeOffset.UtcNow;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    public static WorkflowCampaign Create(
        TenantId          tenantId,
        Guid              businessUnitId,
        string            name,
        CampaignSegmentId segmentId,
        string?           description = null,
        CampaignBudget?   budget      = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CampaignDomainException("Workflow campaign name is required.");

        if (businessUnitId == Guid.Empty)
            throw new CampaignDomainException("BusinessUnitId is required for a workflow campaign.");

        if (segmentId is null || segmentId.Value == Guid.Empty)
            throw new CampaignDomainException("SegmentId is required for a workflow campaign.");

        var campaign = new WorkflowCampaign(
            WorkflowCampaignId.New(), tenantId, businessUnitId,
            name.Trim(), description?.Trim(), segmentId, budget);

        campaign.RaiseDomainEvent(new WorkflowCampaignCreated(
            campaign.Id.Value, tenantId.Value, businessUnitId,
            name, DateTimeOffset.UtcNow));

        return campaign;
    }

    // ── Graph Mutation ────────────────────────────────────────────────────────

    /// <summary>
    /// Adds a new step node to the workflow graph.
    /// Only permitted while the campaign is in Draft status.
    /// </summary>
    public WorkflowStep AddStep(
        string         name,
        StepActionType actionType,
        Guid?          emailTemplateId = null,
        Guid?          smsTemplateId   = null,
        string?        tagName         = null,
        int?           delayHours      = null)
    {
        GuardDraft("add steps to");

        if (string.IsNullOrWhiteSpace(name))
            throw new CampaignDomainException("Step name is required.");

        var stepId  = StepId.New();
        var ordinal = _steps.Count + 1;

        var step = new WorkflowStep(
            stepId, Id, name, actionType, ordinal,
            emailTemplateId, smsTemplateId, tagName, delayHours);

        _steps[stepId.Value] = step;
        LastModifiedAt       = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new WorkflowStepAdded(
            Id.Value, TenantId.Value,
            stepId.Value, actionType, DateTimeOffset.UtcNow));

        return step;
    }

    /// <summary>
    /// Adds a directed transition between two existing steps.
    /// Only permitted while the campaign is in Draft status.
    /// Both the source and target steps must belong to this campaign.
    /// </summary>
    public void AddTransition(StepId fromStepId, StepId toStepId, ConditionType condition)
    {
        GuardDraft("add transitions to");

        if (!_steps.TryGetValue(fromStepId.Value, out var fromStep))
            throw new WorkflowStepNotFoundException(fromStepId.Value);

        if (!_steps.ContainsKey(toStepId.Value))
            throw new WorkflowStepNotFoundException(toStepId.Value);

        fromStep.AddTransition(toStepId, condition);
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    // ── Lifecycle Transitions ─────────────────────────────────────────────────

    public void Activate()
    {
        if (Status != WorkflowStatus.Draft && Status != WorkflowStatus.Paused)
            throw new CampaignDomainException(
                $"Cannot activate a workflow campaign in '{Status}' status.");

        if (_steps.Count == 0)
            throw new CampaignDomainException(
                "A workflow campaign must have at least one step before it can be activated.");

        Status         = WorkflowStatus.Active;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new WorkflowCampaignActivated(
            Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    public void Pause(string reason)
    {
        if (Status != WorkflowStatus.Active)
            throw new CampaignDomainException(
                $"Cannot pause a workflow campaign in '{Status}' status.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new CampaignDomainException("A reason is required when pausing a campaign.");

        Status         = WorkflowStatus.Paused;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new WorkflowCampaignPaused(
            Id.Value, TenantId.Value, reason, DateTimeOffset.UtcNow));
    }

    public void Complete()
    {
        if (Status != WorkflowStatus.Active && Status != WorkflowStatus.Paused)
            throw new CampaignDomainException(
                $"Cannot complete a workflow campaign in '{Status}' status.");

        Status         = WorkflowStatus.Completed;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new WorkflowCampaignCompleted(
            Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    // ── Query Helpers ─────────────────────────────────────────────────────────

    /// <summary>Returns the step with the given ID, or null if not found.</summary>
    public WorkflowStep? FindStep(StepId stepId)
        => _steps.GetValueOrDefault(stepId.Value);

    /// <summary>Confirms this campaign is currently accepting new enrollments.</summary>
    public bool IsAcceptingEnrollments() => Status == WorkflowStatus.Active;

    // ── Guards ────────────────────────────────────────────────────────────────

    private void GuardDraft(string operation)
    {
        if (Status != WorkflowStatus.Draft)
            throw new CampaignDomainException(
                $"Cannot {operation} a workflow campaign that is no longer in Draft status.");
    }
}
