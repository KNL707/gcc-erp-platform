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

// ── CAM-BUDGET-0 foundations (2026-10-03) ─────────────────────────────────────
// Used by CampaignSpendItem (Phase 1). Values are additive; no existing
// campaign rows are affected. Soft/hard limit behaviour is feature-flagged
// later — these enums only classify spend lines.

/// <summary>
/// High-level cost category for a campaign spend line.
/// </summary>
public enum SpendCategory
{
    Media = 1,
    Creative = 2,
    Agency = 3,
    Tools = 4,
    Events = 5,
    Other = 6
}

/// <summary>
/// Lifecycle type of a spend line relative to the campaign's planned budget.
/// Planned = forecast line; Committed = PO / reservation; Actual = invoiced / paid.
/// </summary>
public enum SpendType
{
    Planned = 1,
    Committed = 2,
    Actual = 3
}
