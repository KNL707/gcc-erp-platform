using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CampaignManagement.Domain.Entities;

/// <summary>
/// WorkflowStep is an Entity (not a VO) because it needs a stable ID
/// for the adjacency list in the workflow graph.
/// Owned by WorkflowCampaign via EF OwnsMany → CampaignSteps table.
/// </summary>
public sealed class WorkflowStep : Entity<StepId>
{
    // EF Core private constructor — passes a new Guid, never Guid.Empty (rule 5.12)
    private WorkflowStep() : base(new StepId(Guid.NewGuid())) { }

    public string Name { get; private set; } = null!;
    public StepActionType ActionType { get; private set; }
    public int StepOrder { get; private set; }

    /// <summary>
    /// JSON payload for the step action — e.g. templateId for SendEmail,
    /// tag name for AddTag, duration (ISO 8601) for Wait.
    /// </summary>
    public string? ActionData { get; private set; }

    internal static WorkflowStep Create(
        string name,
        StepActionType actionType,
        int stepOrder,
        string? actionData = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Step name is required.", nameof(name));

        return new WorkflowStep
        {
            Name = name,
            ActionType = actionType,
            StepOrder = stepOrder,
            ActionData = actionData
        };
    }
}

/// <summary>
/// StepTransition is an Entity (not a VO) because it needs a stable ID
/// for the adjacency list and supports conditional branching.
/// Owned by WorkflowCampaign via EF OwnsMany → StepTransitions table.
/// </summary>
public sealed class StepTransition : Entity<TransitionId>
{
    // EF Core private constructor
    private StepTransition() : base(new TransitionId(Guid.NewGuid())) { }

    public StepId FromStepId { get; private set; } = null!;
    public StepId ToStepId { get; private set; } = null!;
    public ConditionType Condition { get; private set; }

    internal static StepTransition Create(StepId fromStepId, StepId toStepId, ConditionType condition)
    {
        return new StepTransition
        {
            FromStepId = fromStepId,
            ToStepId = toStepId,
            Condition = condition
        };
    }
}