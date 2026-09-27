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
    Wait = 4,   // first-class step — not an attribute
    // WA-4 Part 2 (Productivity Gap Closure Plan, Track 5) — additive, new
    // value, no existing row's meaning changes. ActionData for this step
    // type is expected to be a JSON blob shaped like:
    //   {"templateName":"...", "languageCode":"en_US", "bodyParameters":["...","..."]}
    // mirroring WhatsAppTemplateVariant's fields — WorkflowStepExecutor's
    // case for this value is not yet written (blocked on CampaignEnrollment/
    // EnrollmentStepAdvanced needing a WhatsAppNumber field first, same gap
    // SegmentMember had before WA-4 Part 2 fixed it there).
    SendWhatsAppMessage = 5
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