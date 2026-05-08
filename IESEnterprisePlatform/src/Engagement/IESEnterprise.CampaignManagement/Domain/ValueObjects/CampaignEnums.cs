namespace IESEnterprise.CampaignManagement.Domain.ValueObjects;

/// <summary>
/// Lifecycle state for a SingleSendCampaign (simple email / A/B).
/// </summary>
public enum SingleSendStatus
{
    Draft,
    Scheduled,
    Sent,
    Completed
}

/// <summary>
/// Lifecycle state for a WorkflowCampaign (multi-step / automated).
/// </summary>
public enum WorkflowStatus
{
    Draft,
    Active,
    Paused,
    Completed
}

/// <summary>
/// Indicates whether a campaign segment is derived from a CRM dynamic query
/// or a static uploaded contact list snapshot.
/// </summary>
public enum SegmentSourceType
{
    /// <summary>A live CRM segment query — membership is resolved at execution time.</summary>
    DynamicCrm,

    /// <summary>A static uploaded list — membership is fixed at upload time.</summary>
    StaticList
}

/// <summary>
/// The type of action a workflow step performs.
/// </summary>
public enum StepActionType
{
    SendEmail,
    SendSms,
    AddTag,

    /// <summary>Introduces a time-based delay between steps.</summary>
    Wait
}

/// <summary>
/// Condition evaluated on a transition to determine which outbound path to take.
/// </summary>
public enum ConditionType
{
    /// <summary>Always taken — the default/fallthrough path.</summary>
    Default,
    LinkClicked,
    EmailOpened,
    NoResponse,
    TagAdded
}

/// <summary>
/// Lifecycle state for a contact's enrollment in a WorkflowCampaign.
/// </summary>
public enum EnrollmentStatus
{
    Enrolled,
    InProgress,
    Completed,

    /// <summary>Contact was explicitly removed or unsubscribed before completion.</summary>
    Exited
}

/// <summary>
/// The nature of an explicit business-level response from a contact.
/// Engagement signals (opens/clicks) are analytics concerns, not domain responses.
/// </summary>
public enum ResponseType
{
    Interested,
    NotInterested,
    RequestedDemo,
    Unsubscribed
}

/// <summary>
/// Lifecycle state for a CampaignSegment aggregate.
/// </summary>
public enum SegmentStatus
{
    Active,
    Archived
}
