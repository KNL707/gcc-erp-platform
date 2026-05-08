using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CampaignManagement.Domain.Entities;

/// <summary>
/// Represents an outbound transition from a WorkflowStep to a target step,
/// taken when a specified condition is met.
///
/// Linear path: one transition with ConditionType.Default.
/// Branching: multiple transitions from same step, each with a distinct condition.
/// </summary>
public sealed class StepTransition : Entity<TransitionId>
{
    public StepId OwnerStepId { get; private set; } = null!;
    public StepId TargetStepId { get; private set; } = null!;
    public ConditionType Condition { get; private set; }

    // EF Core constructor
    private StepTransition() : base(new TransitionId(Guid.NewGuid())) { }

    internal StepTransition(
        TransitionId transitionId,
        StepId ownerStepId,
        StepId targetStepId,
        ConditionType condition) : base(transitionId)
    {
        OwnerStepId = ownerStepId;
        TargetStepId = targetStepId;
        Condition = condition;
    }
}

/// <summary>
/// A node in the WorkflowCampaign graph.
/// Owns its action descriptor and outbound transitions.
///
/// ActionType == Wait: DelayHours must be provided.
/// ActionType == SendEmail: EmailTemplateId must be provided.
/// ActionType == SendSms: SmsTemplateId must be provided.
/// ActionType == AddTag: TagName must be provided.
/// </summary>
public sealed class WorkflowStep : Entity<StepId>
{
    public WorkflowCampaignId CampaignId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public StepActionType ActionType { get; private set; }

    // Action parameters — only the relevant field is populated per ActionType
    public Guid? EmailTemplateId { get; private set; }
    public Guid? SmsTemplateId { get; private set; }
    public string? TagName { get; private set; }
    public int? DelayHours { get; private set; }

    /// <summary>
    /// Ordinal position — used for display ordering only, not graph traversal.
    /// Graph traversal uses transitions.
    /// </summary>
    public int Ordinal { get; private set; }

    private readonly List<StepTransition> _transitions = [];
    public IReadOnlyList<StepTransition> Transitions => _transitions.AsReadOnly();

    // EF Core constructor
    private WorkflowStep() : base(new StepId(Guid.NewGuid())) { }

    internal WorkflowStep(
        StepId stepId,
        WorkflowCampaignId campaignId,
        string name,
        StepActionType actionType,
        int ordinal,
        Guid? emailTemplateId,
        Guid? smsTemplateId,
        string? tagName,
        int? delayHours) : base(stepId)
    {
        ValidateAction(actionType, emailTemplateId, smsTemplateId, tagName, delayHours);

        CampaignId = campaignId;
        Name = name.Trim();
        ActionType = actionType;
        Ordinal = ordinal;
        EmailTemplateId = emailTemplateId;
        SmsTemplateId = smsTemplateId;
        TagName = tagName?.Trim();
        DelayHours = delayHours;
    }

    internal StepTransition AddTransition(StepId targetStepId, ConditionType condition)
    {
        if (targetStepId.Value == Id.Value)
            throw new CampaignDomainException("A step cannot transition to itself.");

        // Prevent duplicate condition on same step (one outbound path per condition type)
        if (_transitions.Any(t => t.Condition == condition))
            throw new CampaignDomainException(
                $"Step '{Name}' already has a transition for condition '{condition}'.");

        var transition = new StepTransition(
            TransitionId.New(), Id, targetStepId, condition);

        _transitions.Add(transition);
        return transition;
    }

    private static void ValidateAction(
        StepActionType actionType,
        Guid? emailTemplateId,
        Guid? smsTemplateId,
        string? tagName,
        int? delayHours)
    {
        switch (actionType)
        {
            case StepActionType.SendEmail when emailTemplateId is null || emailTemplateId == Guid.Empty:
                throw new CampaignDomainException("EmailTemplateId is required for a SendEmail step.");

            case StepActionType.SendSms when smsTemplateId is null || smsTemplateId == Guid.Empty:
                throw new CampaignDomainException("SmsTemplateId is required for a SendSms step.");

            case StepActionType.AddTag when string.IsNullOrWhiteSpace(tagName):
                throw new CampaignDomainException("TagName is required for an AddTag step.");

            case StepActionType.Wait when delayHours is null || delayHours < 1:
                throw new CampaignDomainException("DelayHours must be at least 1 for a Wait step.");
        }
    }
}