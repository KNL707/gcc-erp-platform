using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CampaignManagement.Domain.DomainEvents;

// ── Segment ───────────────────────────────────────────────────────────────────

public sealed record CampaignSegmentCreated(
    Guid CampaignSegmentId,
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record CampaignSegmentArchived(
    Guid CampaignSegmentId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ── SingleSend ────────────────────────────────────────────────────────────────

public sealed record SingleSendCampaignCreated(
    Guid SingleSendCampaignId,
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    bool IsAbTest,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record CampaignScheduled(
    Guid SingleSendCampaignId,
    Guid TenantId,
    DateTimeOffset ScheduledAt,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record CampaignSent(
    Guid SingleSendCampaignId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record SingleSendCampaignCompleted(
    Guid SingleSendCampaignId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record WinningVariantSelected(
    Guid SingleSendCampaignId,
    Guid TenantId,
    string WinningLabel,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ── Workflow ──────────────────────────────────────────────────────────────────

public sealed record WorkflowCampaignCreated(
    Guid WorkflowCampaignId,
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record WorkflowStepAdded(
    Guid WorkflowCampaignId,
    Guid TenantId,
    Guid StepId,
    string StepName,
    DateTimeOffset OccurredAt) : IDomainEvent;
public sealed record WorkflowStepRemoved(
    Guid WorkflowCampaignId,
    Guid TenantId,
    Guid StepId,
    int RemovedTransitionCount,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record WorkflowTransitionAdded(
    Guid WorkflowCampaignId,
    Guid TenantId,
    Guid TransitionId,
    Guid FromStepId,
    Guid ToStepId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record WorkflowCampaignActivated(
    Guid WorkflowCampaignId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record WorkflowCampaignPaused(
    Guid WorkflowCampaignId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record WorkflowCampaignCompleted(
    Guid WorkflowCampaignId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ── Enrollment ────────────────────────────────────────────────────────────────

public sealed record CampaignEnrollmentCreated(
    Guid CampaignEnrollmentId,
    Guid TenantId,
    Guid WorkflowCampaignId,
    Guid ContactId,
    DateTimeOffset OccurredAt) : IDomainEvent;

// This event fires every time an enrollment moves to a new step — whether
// via the initial enroll (first step) or AdvanceStep() (subsequent steps).
// The WorkflowStepExecutor consumer listens for this and triggers the
// actual action (send email / alert SDR / tag contact / wait / send
// WhatsApp message).
//
// Session 3: ContactEmail added so the event is self-contained (same
// philosophy as CampaignResponseRecorded) — WorkflowStepExecutor never
// needs a cross-context CRM lookup or an extra CampaignEnrollment query
// just to send an email (ADR-004).
//
// FIX (Track 5 hardening session, post-WA-4): added ITenantScopedMessage.
// This event's own TenantId property already satisfied the interface's
// only member — it was simply never tagged when this record was written,
// well before ITenantScopedMessage existed. Without the tag,
// TenantContextConsumeFilter<T> silently no-ops for this message type
// exactly as its own doc comment warns ("messages without this marker are
// silently no-oped... potential wrong-tenant write risk") — confirmed as
// the root cause of WorkflowStepExecutor faulting on every step type
// (Email/AlertSDR/TagContact/Wait/SendWhatsAppMessage alike) with
// "Tenant has not been resolved for this request" the moment
// IActivityRepository became a constructor dependency and its
// ActivityLogDbContext factory tried to read the (never-populated)
// ambient ITenantContext. No other file needs to change — the filter is
// already registered globally (Api/Program.cs's
// cfg.UseConsumeFilter(typeof(TenantContextConsumeFilter<>), ctx)) and
// already runs, in the same DI scope, before MassTransit constructs
// WorkflowStepExecutor — it just had nothing to act on for this message
// type until now. This is the same mechanism already proven working for
// CampaignResponseRecorded below.
public sealed record EnrollmentStepAdvanced(
    Guid EnrollmentId,
    Guid TenantId,
    Guid BusinessUnitId,
    Guid WorkflowCampaignId,
    Guid ContactId,
    Guid StepId,
    string? ContactEmail,
    DateTimeOffset OccurredAt,
    // WA-4 Part 2 (Productivity Gap Closure Plan, Track 5) — appended after
    // OccurredAt (rule 5.24 — optional params must trail required ones in a
    // positional record), so every existing raise-site of this event keeps
    // compiling unchanged. Same self-contained-event philosophy as
    // ContactEmail above: WorkflowStepExecutor must never need a
    // cross-context CRM lookup to execute a SendWhatsAppMessage step
    // (ADR-004) — the number has to already be on the event.
    string? ContactWhatsAppNumber = null) : IDomainEvent, ITenantScopedMessage;

public sealed record EnrollmentCompleted(
    Guid CampaignEnrollmentId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record EnrollmentExited(
    Guid CampaignEnrollmentId,
    Guid TenantId,
    string Reason,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ── Response (cross-context → CRM creates Lead) ───────────────────────────────
// This is the ONLY event that crosses context boundaries in Phase 1.
// Outbox dispatcher publishes this to MassTransit → CRM consumer creates a Lead.

public sealed record CampaignResponseRecorded(
    Guid CampaignResponseId,
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ContactId,
    Guid CampaignId,
    string ResponseType,   // primitive string — not enum ref
    string? Notes,         // carried through from CampaignResponse.Record() so
                           // the CRM consumer can seed the Lead's Description
                           // with real context instead of a generic sentence
    string? CampaignName,  // client-supplied at the point of recording (the
                           // picker already knows it) — self-contained event,
                           // same philosophy as EnrollmentStepAdvanced's
                           // ContactEmail: avoids a cross-context lookup from
                           // the CRM consumer back into CampaignManagement
    DateTimeOffset OccurredAt) : IDomainEvent, ITenantScopedMessage;

// ADR-004 compliance: CampaignManagement never touches CrmDbContext or the
// Contact aggregate directly. This event is the only bridge.
public sealed record ContactTagRequested(
    Guid ContactId,
    Guid TenantId,
    Guid BusinessUnitId,
    string Tag,
    DateTimeOffset OccurredAt) : IDomainEvent;
// Raised by CampaignSegment.Unarchive()
public sealed record CampaignSegmentUnarchived(
    Guid SegmentId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

// Raised by CampaignSegment.Rename()
public sealed record CampaignSegmentRenamed(
    Guid SegmentId,
    Guid TenantId,
    string NewName,
    DateTimeOffset OccurredAt) : IDomainEvent;

// Raised by SingleSendCampaign.Cancel()
public sealed record SingleSendCampaignCancelled(
    Guid CampaignId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

// Raised by SingleSendCampaign.UpdateDetails()
public sealed record SingleSendCampaignUpdated(
    Guid CampaignId,
    Guid TenantId,
    string NewName,
    DateTimeOffset? NewScheduledAt,
    DateTimeOffset OccurredAt,
    CampaignBudget? NewBudget = null) : IDomainEvent;   

// Raised by WorkflowCampaign.Resume()
public sealed record WorkflowCampaignResumed(
    Guid CampaignId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record EmailTemplateCreated(
    Guid TemplateId, Guid TenantId, Guid BusinessUnitId, string Name, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record EmailTemplateArchived(
    Guid TemplateId, Guid TenantId, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record SegmentMembersAdded(
    Guid SegmentId, Guid TenantId, int Count, DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record SegmentMemberRemoved(
    Guid SegmentId, Guid TenantId, Guid ContactId, DateTimeOffset OccurredAt) : IDomainEvent;