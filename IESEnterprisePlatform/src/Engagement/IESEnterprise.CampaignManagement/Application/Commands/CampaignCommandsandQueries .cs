using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CampaignManagement.Application.Commands;

// ── Segment Commands ──────────────────────────────────────────────────────────

[Permission("Segment:Create")]
public sealed record CreateCampaignSegmentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string Description,
    int SourceType,             // maps to SegmentSourceType enum
    string ExternalReferenceId)
    : ICommand<Guid>, IBusinessUnitScoped;

[Permission("Segment:Manage")]
public sealed record ArchiveCampaignSegmentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignSegmentId)
    : ICommand, IBusinessUnitScoped;

// ── SingleSend Commands ───────────────────────────────────────────────────────

[Permission("Campaign:Create")]
public sealed record CreateSingleSendCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    Guid SegmentId,
    string VariantATemplateId,
    decimal VariantASplitRatio,
    string VariantALabel,
    string Channel = "Email",
    string? WhatsAppTemplateName = null,
    string? WhatsAppTemplateLanguageCode = null,
    List<string>? WhatsAppTemplateBodyParameters = null,
    // MM-3 — appended last, optional, rule 5.24.
    decimal? BudgetAmount = null,
    string? BudgetCurrency = null)
    : ICommand<Guid>, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record ScheduleSingleSendCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SingleSendCampaignId,
    DateTimeOffset ScheduledAt)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record MarkCampaignSentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SingleSendCampaignId)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record CompleteSingleSendCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SingleSendCampaignId)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:Manage")]
public sealed record SelectWinningVariantCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SingleSendCampaignId,
    string WinningLabel)
    : ICommand, IBusinessUnitScoped;

// ── Queries ───────────────────────────────────────────────────────────────────

[Permission("Campaign:Read")]
public sealed record ListCampaignSegmentsQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    bool IncludeArchived = false)
    : IQuery<IReadOnlyList<CampaignSegmentDto>>, IBusinessUnitScoped;

[Permission("Campaign:Read")]
public sealed record ListSingleSendCampaignsQuery(
    Guid TenantId,
    Guid BusinessUnitId)
    : IQuery<IReadOnlyList<SingleSendCampaignDto>>, IBusinessUnitScoped;

[Permission("Campaign:Read")]
public sealed record ListWorkflowCampaignsQuery(
    Guid TenantId,
    Guid BusinessUnitId)
    : IQuery<IReadOnlyList<WorkflowCampaignDto>>, IBusinessUnitScoped;

[Permission("Campaign:Read")]
public sealed record ListEnrollmentsQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId)
    : IQuery<IReadOnlyList<EnrollmentDto>>, IBusinessUnitScoped;

[Permission("Campaign:Read")]
public sealed record ListCampaignResponsesQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId)
    : IQuery<IReadOnlyList<CampaignResponseDto>>, IBusinessUnitScoped;

// ── DTOs ──────────────────────────────────────────────────────────────────────

public sealed record CampaignSegmentDto(
    Guid Id,
    string Name,
    string Description,
    string SourceType,
    string? ExternalReferenceId,
    bool IsArchived,
    DateTimeOffset CreatedAt);

public sealed record SingleSendCampaignDto(
    Guid Id,
    string Name,
    string Status,
    bool IsAbTest,
    Guid SegmentId,
    DateTimeOffset? ScheduledAt,
    string? WinningLabel,
    DateTimeOffset CreatedAt,
    // MM-3 — appended last, optional, rule 5.24.
    decimal? BudgetAmount = null,
    string? BudgetCurrency = null);

public sealed record WorkflowCampaignDto(
    Guid Id,
    string Name,
    string Description,
    string Status,
    Guid SegmentId,
    int StepCount,
    DateTimeOffset CreatedAt);

public sealed record EnrollmentDto(
    Guid Id,
    Guid ContactId,
    string Status,
    DateTimeOffset EnrolledAt,
    DateTimeOffset? CompletedAt,
    Guid? CurrentStepId);

public sealed record CampaignResponseDto(
    Guid Id,
    Guid ContactId,
    Guid CampaignId,
    string ResponseType,
    string? Notes,
    DateTimeOffset RecordedAt);

public sealed record GetWorkflowCampaignQuery(Guid TenantId, Guid CampaignId)
    : IQuery<WorkflowCampaignDetailDto?>;

public sealed record WorkflowStepDto(
    Guid StepId,
    int Order,
    string Label,
    string ActionType);

public sealed record StepTransitionDto(
    Guid TransitionId,
    Guid FromStepId,
    Guid ToStepId,
    string ConditionType);

public sealed record WorkflowCampaignDetailDto(
    Guid Id,
    string Name,
    string? Description,
    string Status,
    int StepCount,
    DateTimeOffset CreatedAt,
    IReadOnlyList<WorkflowStepDto> Steps,
    IReadOnlyList<StepTransitionDto> Transitions);

// Delete Draft workflow — only valid while Status == Draft.
// Domain method: campaign.Delete() or simply remove from repo.
[Permission("Campaign:Manage")]
public sealed record DeleteWorkflowCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId)
    : ICommand, IBusinessUnitScoped;

// Remove a step (and the transitions touching it) from a Draft workflow.
// Only valid while Status == Draft — enforced by WorkflowCampaign.RemoveStep().
[Permission("Campaign:Manage")]
public sealed record RemoveWorkflowStepCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId,
    Guid StepId)
    : ICommand, IBusinessUnitScoped;

// ── Missing SingleSend Commands ───────────────────────────────────────────────

// Cancel Scheduled campaign — returns it to Draft status.
// Domain method: campaign.Cancel() — add to SingleSendCampaign aggregate.
[Permission("Campaign:Manage")]
public sealed record CancelSingleSendCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SingleSendCampaignId)
    : ICommand, IBusinessUnitScoped;

// Delete Draft campaign — only valid while Status == Draft.
[Permission("Campaign:Manage")]
public sealed record DeleteSingleSendCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SingleSendCampaignId)
    : ICommand, IBusinessUnitScoped;

// Update name and/or scheduled time (inline edit on detail screen).
[Permission("Campaign:Manage")]
public sealed record UpdateSingleSendCampaignCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SingleSendCampaignId,
    string Name,
    DateTimeOffset? ScheduledAt,
    // MM-3 — appended last, optional, rule 5.24.
    decimal? BudgetAmount = null,
    string? BudgetCurrency = null)
    : ICommand, IBusinessUnitScoped;

// ── Missing Segment Commands ──────────────────────────────────────────────────

// Rename — updates Name only.
[Permission("Segment:Manage")]
public sealed record RenameCampaignSegmentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignSegmentId,
    string NewName)
    : ICommand, IBusinessUnitScoped;

// Unarchive — reverses Archive(). Add segment.Unarchive() to domain aggregate.
[Permission("Segment:Manage")]
public sealed record UnarchiveCampaignSegmentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignSegmentId)
    : ICommand, IBusinessUnitScoped;

// ── Missing Query ─────────────────────────────────────────────────────────────

// Full detail for a single send campaign — used by SingleSendCampaignDetail.razor.
// Returns SingleSendCampaignDetailDto (already declared in ApiClient.cs —
// add the same record to CampaignCommandsAndQueries.cs for the Application layer).
[Permission("Campaign:Read")]
public sealed record GetSingleSendCampaignQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SingleSendCampaignId)
    : IQuery<SingleSendCampaignDetailDto?>, IBusinessUnitScoped;

// NOTE: SingleSendCampaignDetailDto must also be declared here (Application layer)
// to avoid a cross-layer reference to the ApiClient DTO.
// Copy the record from ApiClient.cs into this file:
public sealed record SingleSendCampaignDetailDto(
    Guid Id, string Name, string Status, bool IsAbTest,
    Guid SegmentId, string? SegmentName,
    DateTimeOffset? ScheduledAt, DateTimeOffset CreatedAt,
    string VariantATemplateId, string VariantALabel, decimal VariantASplitRatio,
    string? VariantBTemplateId, string? VariantBLabel, decimal? VariantBSplitRatio,
    string Channel = "Email",
    string? WhatsAppTemplateName = null,
    string? WhatsAppTemplateLanguageCode = null,
    IReadOnlyList<string>? WhatsAppTemplateBodyParameters = null,
    // MM-3 — appended last, optional, rule 5.24.
    decimal? BudgetAmount = null,
    string? BudgetCurrency = null);
//
// Then update ApiClient.cs to use DateTimeOffset? (not DateTime?) to match.

// ── EmailTemplate Commands ────────────────────────────────────────────────────

[Permission("Campaign:ManageTemplates")]
public sealed record CreateEmailTemplateCommand(
    Guid TenantId, Guid BusinessUnitId, string Name, string Subject,
    string HtmlBody, string? PlainTextFallback = null)
    : ICommand<Guid>, IBusinessUnitScoped;

[Permission("Campaign:ManageTemplates")]
public sealed record UpdateEmailTemplateCommand(
    Guid TenantId, Guid BusinessUnitId, Guid TemplateId, string Name,
    string Subject, string HtmlBody, string? PlainTextFallback)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:ManageTemplates")]
public sealed record ArchiveEmailTemplateCommand(
    Guid TenantId, Guid BusinessUnitId, Guid TemplateId)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:ManageTemplates")]
public sealed record UnarchiveEmailTemplateCommand(
    Guid TenantId, Guid BusinessUnitId, Guid TemplateId)
    : ICommand, IBusinessUnitScoped;

// ── EmailTemplate Queries ─────────────────────────────────────────────────────

[Permission("Campaign:Read")]
public sealed record ListEmailTemplatesQuery(
    Guid TenantId, Guid BusinessUnitId, bool IncludeArchived = false)
    : IQuery<IReadOnlyList<EmailTemplateDto>>, IBusinessUnitScoped;

[Permission("Campaign:Read")]
public sealed record GetEmailTemplateQuery(Guid TenantId, Guid TemplateId)
    : IQuery<EmailTemplateDetailDto?>;

// ── EmailTemplate DTOs ────────────────────────────────────────────────────────

public sealed record EmailTemplateDto(
    Guid Id, string Name, string Subject, bool IsArchived, DateTimeOffset CreatedAt);

public sealed record EmailTemplateDetailDto(
    Guid Id, string Name, string Subject, string HtmlBody,
    string? PlainTextFallback, bool IsArchived, DateTimeOffset CreatedAt);

/// <summary>Session 2: carries the recipient's email address alongside the
/// ContactId, captured at add-time from whatever the caller already has in
/// hand (e.g. a CRM contact picker) — see SegmentMember.cs for why this is
/// denormalized rather than looked up at send time.</summary>
public sealed record SegmentMemberInput(Guid ContactId, string? Email, string? WhatsAppNumber = null);

[Permission("Segment:Manage")]
public sealed record AddSegmentMembersCommand(
    Guid TenantId, Guid BusinessUnitId, Guid CampaignSegmentId, IReadOnlyList<SegmentMemberInput> Members)
    : ICommand, IBusinessUnitScoped;

[Permission("Segment:Manage")]
public sealed record RemoveSegmentMemberCommand(
    Guid TenantId, Guid BusinessUnitId, Guid CampaignSegmentId, Guid ContactId)
    : ICommand, IBusinessUnitScoped;

[Permission("Campaign:Read")]
public sealed record GetSegmentMembersQuery(Guid TenantId, Guid CampaignSegmentId)
    : IQuery<IReadOnlyList<SegmentMemberDto>>;

public sealed record SegmentMemberDto(Guid ContactId, string? Email, DateTimeOffset AddedAt, string? WhatsAppNumber = null);

[Permission("Campaign:Read")]
public sealed record GetCampaignSendStatusQuery(Guid TenantId, Guid SingleSendCampaignId)
    : IQuery<CampaignSendStatusDto>;

public sealed record CampaignSendStatusDto(
    int Total, int Queued, int Sent, int Failed);

// ── Campaign Performance (Email Tracking — Resend) ───────────────────────────
// Single Send only. RecipientCount = max(segment member count, attempt count) —
// a contact removed from the segment after sending still has an attempt row
// and must not be under-counted. TrackingApplicable is false for
// Channel == WhatsApp: Resend never sees those sends, so every engagement
// field would otherwise render a truthful-looking but meaningless 0%.

[Permission("Campaign:Read")]
public sealed record GetCampaignPerformanceQuery(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SingleSendCampaignId)
    : IQuery<CampaignPerformanceDto?>, IBusinessUnitScoped;

public sealed record CampaignPerformanceDto(
    Guid CampaignId,
    string CampaignName,
    string Status,
    string Channel,
    bool IsAbTest,
    bool TrackingApplicable,
    int RecipientCount,
    int SentCount,
    int FailedCount,
    int QueuedCount,
    int DeliveredCount,
    int UniqueOpenCount,
    int UniqueClickCount,
    int TotalClickCount,
    int BouncedCount,
    int ComplainedCount,
    decimal OpenRate,
    decimal ClickRate,
    decimal BounceRate,
    decimal ComplaintRate,
    IReadOnlyList<CampaignRecipientRowDto> Rows,
    IReadOnlyList<CampaignTopLinkDto> TopLinks,
    IReadOnlyList<CampaignVariantPerformanceDto>? Variants);

public sealed record CampaignRecipientRowDto(
    Guid ContactId,
    string? Email,
    string? VariantLabel,
    string Status,
    DateTimeOffset? SentAt,
    DateTimeOffset? DeliveredAt,
    DateTimeOffset? OpenedAt,
    int OpenCount,
    DateTimeOffset? ClickedAt,
    int ClickCount,
    string? LastClickUrl,
    DateTimeOffset? BouncedAt,
    string? BounceReason,
    string? ErrorMessage);

public sealed record CampaignTopLinkDto(string LinkUrl, int ClickCount);

public sealed record CampaignVariantPerformanceDto(
    string VariantLabel,
    int SentCount,
    int UniqueOpenCount,
    int UniqueClickCount,
    decimal OpenRate,
    decimal ClickRate);

// ── SDR Notifications (Option B — per-user read tracking) ───────────────────
// ADD THIS SECTION to wherever CampaignManagement's existing
// [Context]CommandsAndQueries.cs file lives (not a new file if that's the
// established convention — I don't have that file's current content, so
// this is presented standalone; merge in rather than creating a second file
// if a naming collision would result).

public sealed record SdrNotificationDto(
    Guid SdrNotificationId, Guid ContactId, string Message, DateTimeOffset CreatedAt, bool IsRead);

// ⚠️ PERMISSION GAP — READ BEFORE DEPLOYING:
// None of the 4 target roles (Sales Representative, Sales Manager / Director,
// Lead Generation Specialist, Customer Service Rep) currently hold
// "Campaign:ViewSdrNotifications" in their seeded Permissions set — 3 of the
// 4 (all but Lead Generation Specialist) have ZERO Campaign:* permissions at
// all today. This attribute is required for the architecture test
// (All_commands_must_have_PermissionAttribute) to pass, but if
// AuthorisationBehaviour actually enforces it at runtime, NO ONE can call
// this until SystemRoleSeeder (or the roles directly) grants
// "Campaign:ViewSdrNotifications" to all 4 roles. This was NOT done as part
// of this change — it needs its own deliberate role-seeding update.

[Permission("Campaign:ViewSdrNotifications")]
public sealed record GetMySdrNotificationsQuery(
    Guid TenantId, Guid BusinessUnitId, Guid UserId, IReadOnlyList<string> UserRoles)
    : IQuery<IReadOnlyList<SdrNotificationDto>>;

[Permission("Campaign:ViewSdrNotifications")]
public sealed record GetUnreadSdrNotificationCountQuery(
    Guid TenantId, Guid BusinessUnitId, Guid UserId, IReadOnlyList<string> UserRoles)
    : IQuery<int>;

[Permission("Campaign:ViewSdrNotifications")]
public sealed record MarkSdrNotificationReadCommand(
    Guid TenantId, Guid BusinessUnitId, Guid SdrNotificationId, Guid UserId)
    : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}