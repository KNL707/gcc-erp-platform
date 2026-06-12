namespace IESEnterprise.CampaignManagement.Domain.ValueObjects;

public enum SegmentSourceType
{
    DynamicCrm = 1,
    StaticList = 2
}

public enum StepActionType
{
    SendEmail = 1,
    AlertSDR = 2,
    TagContact = 3,
    Wait = 4   // first-class step — not an attribute
}

public enum ConditionType
{
    Default = 1,
    LinkClicked = 2,
    EmailOpened = 3,
    NoResponse = 4,
    TagAdded = 5
}

public enum ResponseType
{
    Interested = 1,
    NotInterested = 2,
    RequestedDemo = 3,
    Unsubscribed = 4
}

public enum SingleSendStatus
{
    Draft = 1,
    Scheduled = 2,
    Sent = 3,
    Completed = 4
}

public enum WorkflowStatus
{
    Draft = 1,
    Active = 2,
    Paused = 3,
    Completed = 4
}

public enum EnrollmentStatus
{
    Enrolled = 1,
    InProgress = 2,
    Completed = 3,
    Exited = 4
}