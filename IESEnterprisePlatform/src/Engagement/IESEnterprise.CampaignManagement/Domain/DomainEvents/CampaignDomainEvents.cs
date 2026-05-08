using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CampaignManagement.Domain.DomainEvents;

// ── CampaignSegment Events ────────────────────────────────────────────────────

public sealed record CampaignSegmentCreated(
    Guid   SegmentId,
    Guid   TenantId,
    string Name,
    SegmentSourceType SourceType,
    Guid   ExternalReferenceId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record CampaignSegmentArchived(
    Guid   SegmentId,
    Guid   TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ── SingleSendCampaign Events ─────────────────────────────────────────────────

public sealed record SingleSendCampaignCreated(
    Guid   CampaignId,
    Guid   TenantId,
    Guid   BusinessUnitId,
    string Name,
    bool   IsAbTest,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record CampaignScheduled(
    Guid   CampaignId,
    Guid   TenantId,
    DateTimeOffset ScheduledAt,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record CampaignSent(
    Guid   CampaignId,
    Guid   TenantId,
    DateTimeOffset SentAt,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record SingleSendCampaignCompleted(
    Guid   CampaignId,
    Guid   TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record WinningVariantSelected(
    Guid   CampaignId,
    Guid   TenantId,
    Guid   WinningEmailTemplateId,
    string WinningLabel,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ── WorkflowCampaign Events ───────────────────────────────────────────────────

public sealed record WorkflowCampaignCreated(
    Guid   CampaignId,
    Guid   TenantId,
    Guid   BusinessUnitId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record WorkflowStepAdded(
    Guid   CampaignId,
    Guid   TenantId,
    Guid   StepId,
    StepActionType ActionType,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record WorkflowCampaignActivated(
    Guid   CampaignId,
    Guid   TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record WorkflowCampaignPaused(
    Guid   CampaignId,
    Guid   TenantId,
    string Reason,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record WorkflowCampaignCompleted(
    Guid   CampaignId,
    Guid   TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ── CampaignEnrollment Events ─────────────────────────────────────────────────

public sealed record CampaignEnrollmentCreated(
    Guid   EnrollmentId,
    Guid   TenantId,
    Guid   WorkflowCampaignId,
    Guid   ContactId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record EnrollmentStepAdvanced(
    Guid   EnrollmentId,
    Guid   TenantId,
    Guid   FromStepId,
    Guid   ToStepId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record EnrollmentCompleted(
    Guid   EnrollmentId,
    Guid   TenantId,
    Guid   ContactId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record EnrollmentExited(
    Guid   EnrollmentId,
    Guid   TenantId,
    Guid   ContactId,
    string Reason,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ── CampaignResponse Events ───────────────────────────────────────────────────

/// <summary>
/// Cross-context integration event. Published via MassTransit Transactional Outbox.
/// CRM subscribes to this event to create or update a Lead (Nurture Campaign path).
/// </summary>
public sealed record CampaignResponseRecorded(
    Guid   ResponseId,
    Guid   TenantId,
    Guid   BusinessUnitId,
    Guid   CampaignId,
    Guid   ContactId,
    ResponseType ResponseType,
    DateTimeOffset OccurredAt) : IDomainEvent;
