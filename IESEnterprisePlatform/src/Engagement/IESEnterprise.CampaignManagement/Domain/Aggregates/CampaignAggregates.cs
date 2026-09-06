using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Aggregates;

// ─────────────────────────────────────────────────────────────────────────────
// CampaignSegment — Active → Archived
// Reusable audience definition. Source references CRM or a static list.
// Contact membership validation lives in Application layer (cannot cross context).
// ─────────────────────────────────────────────────────────────────────────────

public sealed class CampaignSegment : AggregateRoot<CampaignSegmentId>
{
    private CampaignSegment() : base(new CampaignSegmentId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public SegmentSource Source { get; private set; } = null!;
    public bool IsArchived { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private readonly List<SegmentMember> _members = new();
    public IReadOnlyList<SegmentMember> Members => _members.AsReadOnly();

    public static CampaignSegment Create(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        string description,
        SegmentSource source)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CampaignDomainException("Segment name is required.");

        var segment = new CampaignSegment
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            Name = name,
            Description = description ?? string.Empty,
            Source = source,
            IsArchived = false,
            CreatedAt = DateTimeOffset.UtcNow
        };

        segment.RaiseDomainEvent(new CampaignSegmentCreated(
            segment.Id.Value, tenantId.Value, businessUnitId, name, DateTimeOffset.UtcNow));

        return segment;
    }
    /// <summary>
    /// Adds members with their email address captured at add-time (Session 2 —
    /// Send Engine, ADR-004: no cross-context lookup at send time). Existing
    /// members are skipped by ContactId; their Email is NOT updated on a
    /// repeat add — re-add after removal if a refreshed email is needed.
    /// </summary>
    public void AddMembers(IEnumerable<(Guid ContactId, string? Email)> members)
    {
        var toAdd = members
            .Where(m => !_members.Any(existing => existing.ContactId == m.ContactId))
            .ToList();
        if (toAdd.Count == 0) return;

        foreach (var m in toAdd)
            _members.Add(SegmentMember.Create(m.ContactId, m.Email));

        RaiseDomainEvent(new SegmentMembersAdded(
            Id.Value, TenantId.Value, toAdd.Count, DateTimeOffset.UtcNow));
    }

    public void RemoveMember(Guid contactId)
    {
        var member = _members.FirstOrDefault(m => m.ContactId == contactId)
            ?? throw new CampaignDomainException(
                $"Contact '{contactId}' is not a member of segment '{Id}'.");
        _members.Remove(member);
        RaiseDomainEvent(new SegmentMemberRemoved(
            Id.Value, TenantId.Value, contactId, DateTimeOffset.UtcNow));
    }

    public void Archive()
    {
        if (IsArchived)
            throw new CampaignSegmentAlreadyArchivedException(Id.Value);

        IsArchived = true;
        RaiseDomainEvent(new CampaignSegmentArchived(Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>Restores an archived segment to active.</summary>
    public void Unarchive()
    {
        if (!IsArchived)
            throw new CampaignDomainException(
                $"CampaignSegment '{Id.Value}' is not archived.");

        IsArchived = false;
        RaiseDomainEvent(new CampaignSegmentUnarchived(Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>Renames the segment. Valid at any lifecycle stage.</summary>
    public void Rename(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            throw new CampaignDomainException("Segment name cannot be empty.");

        Name = newName;
        RaiseDomainEvent(new CampaignSegmentRenamed(Id.Value, TenantId.Value, newName, DateTimeOffset.UtcNow));
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// SingleSendCampaign — Draft → Scheduled → Sent → Completed
// Supports standard send and A/B test (VariantA + VariantB).
// ─────────────────────────────────────────────────────────────────────────────

// WA-2 (Productivity Gap Closure Plan, Track 5) — NOTE: this enum belongs in
// the Domain/ValueObjects enums file alongside SingleSendStatus/SegmentSource
// per rule 5.14's folder convention, but that file was not available when
// this change was made. Left here temporarily, compiles fine either way —
// MOVE this to the ValueObjects enums file the next time that file is open.
public enum CampaignChannel
{
    Email = 1,
    WhatsApp = 2
}

public sealed class SingleSendCampaign : AggregateRoot<SingleSendCampaignId>
{
    private SingleSendCampaign() : base(new SingleSendCampaignId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public SingleSendStatus Status { get; private set; }
    public bool IsAbTest { get; private set; }
    public EmailVariant? VariantA { get; private set; }
    public EmailVariant? VariantB { get; private set; }
    public string? WinningLabel { get; private set; }
    public Guid SegmentId { get; private set; }
    public DateTimeOffset? ScheduledAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // WA-2 — additive, defaults to Email so every existing row/caller is
    // unaffected (rule 5.24). Metadata only in this session — VariantA/B
    // remain EmailVariant-typed regardless of Channel; a WhatsApp-specific
    // content model is explicitly deferred to WA-4/WA-5, not built here.
    public CampaignChannel Channel { get; private set; } = CampaignChannel.Email;

    // Standard single send
    public static SingleSendCampaign Create(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        Guid segmentId,
        EmailVariant variantA,
        // WA-2 — appended at the end, optional, rule 5.24. Existing callers
        // (CreateSingleSendCampaignHandler etc.) keep compiling unchanged.
        CampaignChannel channel = CampaignChannel.Email)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CampaignDomainException("Campaign name is required.");

        var campaign = new SingleSendCampaign
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            Name = name,
            Status = SingleSendStatus.Draft,
            IsAbTest = false,
            VariantA = variantA,
            SegmentId = segmentId,
            Channel = channel,
            CreatedAt = DateTimeOffset.UtcNow
        };

        // NOTE: SingleSendCampaignCreated's positional shape is NOT modified
        // here — Channel is not threaded into the domain event in this
        // session. Adding a new positional arg to an existing record used
        // at multiple call sites (this one included) is exactly the
        // mis-slotting risk documented as rule 5.38 (Sales/CPQ history) —
        // deliberately not doing that on the strength of a guessed event
        // shape. If Channel needs to reach a consumer later, add it as a
        // named trailing optional param on the event record itself first.
        campaign.RaiseDomainEvent(new SingleSendCampaignCreated(
            campaign.Id.Value, tenantId.Value, businessUnitId, name, false, DateTimeOffset.UtcNow));

        return campaign;
    }

    // A/B test
    public static SingleSendCampaign CreateAbTest(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        Guid segmentId,
        EmailVariant variantA,
        EmailVariant variantB,
        // WA-2 — same pattern as Create() above.
        CampaignChannel channel = CampaignChannel.Email)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CampaignDomainException("Campaign name is required.");

        var campaign = new SingleSendCampaign
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            Name = name,
            Status = SingleSendStatus.Draft,
            IsAbTest = true,
            VariantA = variantA,
            VariantB = variantB,
            SegmentId = segmentId,
            Channel = channel,
            CreatedAt = DateTimeOffset.UtcNow
        };

        campaign.RaiseDomainEvent(new SingleSendCampaignCreated(
            campaign.Id.Value, tenantId.Value, businessUnitId, name, true, DateTimeOffset.UtcNow));

        return campaign;
    }

    public void Schedule(DateTimeOffset scheduledAt)
    {
        if (Status != SingleSendStatus.Draft)
            throw new CampaignNotInDraftException(Id.Value, Status.ToString());

        ScheduledAt = scheduledAt;
        Status = SingleSendStatus.Scheduled;

        RaiseDomainEvent(new CampaignScheduled(
            Id.Value, TenantId.Value, scheduledAt, DateTimeOffset.UtcNow));
    }

    public void MarkSent()
    {
        if (Status != SingleSendStatus.Scheduled)
            throw new CampaignNotScheduledException(Id.Value);

        Status = SingleSendStatus.Sent;
        RaiseDomainEvent(new CampaignSent(Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    public void Complete()
    {
        if (Status != SingleSendStatus.Sent)
            throw new CampaignNotSentException(Id.Value);

        Status = SingleSendStatus.Completed;
        RaiseDomainEvent(new SingleSendCampaignCompleted(
            Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    public void SelectWinningVariant(string winningLabel)
    {
        if (!IsAbTest)
            throw new CampaignNotAbTestException(Id.Value);
        if (Status != SingleSendStatus.Sent && Status != SingleSendStatus.Completed)
            throw new CampaignDomainException(
                $"Winning variant can only be selected when campaign is Sent or Completed. Current: {Status}.");

        WinningLabel = winningLabel;
        RaiseDomainEvent(new WinningVariantSelected(
            Id.Value, TenantId.Value, winningLabel, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Cancels a Scheduled campaign, returning it to Draft.
    /// A Draft campaign that was never scheduled cannot be cancelled — use delete instead.
    /// </summary>
    public void Cancel()
    {
        if (Status != SingleSendStatus.Scheduled)
            throw new CampaignDomainException(
                $"Only Scheduled campaigns can be cancelled. Current status: {Status}.");

        Status = SingleSendStatus.Draft;
        ScheduledAt = null;

        RaiseDomainEvent(new SingleSendCampaignCancelled(Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Updates the campaign name and/or scheduled time.
    /// Only valid while Draft or Scheduled — not after sending.
    /// </summary>
    public void UpdateDetails(string name, DateTimeOffset? scheduledAt)
    {
        if (Status == SingleSendStatus.Sent || Status == SingleSendStatus.Completed)
            throw new CampaignDomainException(
                $"Cannot update a campaign that has already been sent. Current status: {Status}.");

        if (string.IsNullOrWhiteSpace(name))
            throw new CampaignDomainException("Campaign name cannot be empty.");

        Name = name;
        ScheduledAt = scheduledAt;

        RaiseDomainEvent(new SingleSendCampaignUpdated(Id.Value, TenantId.Value, name, scheduledAt, DateTimeOffset.UtcNow));
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// WorkflowCampaign — Draft → Active → Paused → Completed
// Owns graph definition (steps + transitions) ONLY.
// Per-contact execution state lives in CampaignEnrollment.
// ─────────────────────────────────────────────────────────────────────────────

public sealed class WorkflowCampaign : AggregateRoot<WorkflowCampaignId>
{
    private WorkflowCampaign() : base(new WorkflowCampaignId(Guid.NewGuid())) { }

    // Backing lists — EF hydrates Steps and Transitions navigation properties.
    // Known issue #2 (handoff doc §11): _steps dict not re-populated on DB load.
    // FindStep() uses the Steps list directly (safe after EF hydration via Include()).
    private readonly List<WorkflowStep> _steps = new();
    private readonly List<StepTransition> _transitions = new();

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public WorkflowStatus Status { get; private set; }
    public CampaignBudget? Budget { get; private set; }
    public Guid SegmentId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<WorkflowStep> Steps => _steps.AsReadOnly();
    public IReadOnlyList<StepTransition> Transitions => _transitions.AsReadOnly();

    public static WorkflowCampaign Create(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        string description,
        Guid segmentId,
        CampaignBudget? budget = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CampaignDomainException("WorkflowCampaign name is required.");

        var campaign = new WorkflowCampaign
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            Name = name,
            Description = description ?? string.Empty,
            Status = WorkflowStatus.Draft,
            Budget = budget,
            SegmentId = segmentId,
            CreatedAt = DateTimeOffset.UtcNow
        };

        campaign.RaiseDomainEvent(new WorkflowCampaignCreated(
            campaign.Id.Value, tenantId.Value, businessUnitId, name, DateTimeOffset.UtcNow));

        return campaign;
    }

    public StepId AddStep(string name, StepActionType actionType, int stepOrder, string? actionData = null)
    {
        if (Status != WorkflowStatus.Draft)
            throw new WorkflowCampaignNotDraftException(Id.Value);
        if (_steps.Any(s => s.StepOrder == stepOrder))
            throw new DuplicateStepOrderException(Id.Value, stepOrder);

        var step = WorkflowStep.Create(name, actionType, stepOrder, actionData);
        _steps.Add(step);

        RaiseDomainEvent(new WorkflowStepAdded(
            Id.Value, TenantId.Value, step.Id.Value, name, DateTimeOffset.UtcNow));

        return step.Id;
    }

    public TransitionId AddTransition(StepId fromStepId, StepId toStepId, ConditionType condition)
    {
        if (Status != WorkflowStatus.Draft)
            throw new WorkflowCampaignNotDraftException(Id.Value);
        if (_steps.All(s => s.Id.Value != fromStepId.Value))
            throw new StepNotFoundException(fromStepId.Value);
        if (_steps.All(s => s.Id.Value != toStepId.Value))
            throw new StepNotFoundException(toStepId.Value);

        var transition = StepTransition.Create(fromStepId, toStepId, condition);
        _transitions.Add(transition);

        RaiseDomainEvent(new WorkflowTransitionAdded(
            Id.Value, TenantId.Value, transition.Id.Value,
            fromStepId.Value, toStepId.Value, DateTimeOffset.UtcNow));

        return transition.Id;
    }

    public void Activate()
    {
        if (Status != WorkflowStatus.Draft)
            throw new WorkflowCampaignNotDraftException(Id.Value);
        if (!_steps.Any())
            throw new WorkflowCampaignHasNoStepsException(Id.Value);

        Status = WorkflowStatus.Active;
        RaiseDomainEvent(new WorkflowCampaignActivated(
            Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    public void Pause()
    {
        if (Status != WorkflowStatus.Active)
            throw new WorkflowCampaignNotActiveException(Id.Value);

        Status = WorkflowStatus.Paused;
        RaiseDomainEvent(new WorkflowCampaignPaused(
            Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>Resumes a Paused campaign, returning it to Active.</summary>
    public void Resume()
    {
        if (Status != WorkflowStatus.Paused)
            throw new CampaignDomainException(
                $"Only Paused campaigns can be resumed. Current status: {Status}.");

        Status = WorkflowStatus.Active;
        RaiseDomainEvent(new WorkflowCampaignResumed(Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    public void Complete()
    {
        if (Status != WorkflowStatus.Active && Status != WorkflowStatus.Paused)
            throw new CampaignDomainException(
                $"WorkflowCampaign '{Id.Value}' must be Active or Paused to complete.");

        Status = WorkflowStatus.Completed;
        RaiseDomainEvent(new WorkflowCampaignCompleted(
            Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>Safe to call after EF loads via Include(x => x.Steps).</summary>
    public WorkflowStep? FindStep(StepId stepId) =>
        _steps.FirstOrDefault(s => s.Id.Value == stepId.Value);
}

// ─────────────────────────────────────────────────────────────────────────────
// CampaignEnrollment — per-contact execution state for WorkflowCampaign only
// Enrolled → InProgress → Completed / Exited
// ─────────────────────────────────────────────────────────────────────────────

public sealed class CampaignEnrollment : AggregateRoot<CampaignEnrollmentId>
{
    private CampaignEnrollment() : base(new CampaignEnrollmentId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public Guid WorkflowCampaignId { get; private set; }
    public Guid ContactId { get; private set; }

    // Session 3 (Workflow step execution): this parameter already existed on
    // Create() below but was never actually stored anywhere, never included
    // in EnrollmentStepAdvanced, and never passed a real value by
    // EnrollContactHandler — the denormalization the old comment there
    // claimed was done, wasn't. Finishing it here: same pattern as
    // SegmentMember.Email (Session 2) — captured once at enroll-time so
    // WorkflowStepExecutor never needs a cross-context CRM lookup (ADR-004).
    public string? Email { get; private set; }

    public EnrollmentStatus Status { get; private set; }
    public StepId? CurrentStepId { get; private set; }
    public DateTimeOffset EnrolledAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    public static CampaignEnrollment Create(
        TenantId tenantId, Guid businessUnitId, Guid workflowCampaignId,
        Guid contactId, StepId firstStepId, int order, string? contactEmail = null)
    {
        var enrollment = new CampaignEnrollment
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            WorkflowCampaignId = workflowCampaignId,
            ContactId = contactId,
            Email = contactEmail,
            Status = EnrollmentStatus.Enrolled,
            CurrentStepId = firstStepId,
            EnrolledAt = DateTimeOffset.UtcNow
        };

        enrollment.RaiseDomainEvent(new EnrollmentStepAdvanced(
            enrollment.Id.Value,
            tenantId.Value,
            businessUnitId,
            workflowCampaignId,
            contactId,
            firstStepId.Value,
            contactEmail,
            DateTimeOffset.UtcNow));

        return enrollment;
    }

    public void AdvanceStep(StepId nextStepId)
    {
        CurrentStepId = nextStepId;
        Status = EnrollmentStatus.InProgress;

        RaiseDomainEvent(new EnrollmentStepAdvanced(
            Id.Value,
            TenantId.Value,
            BusinessUnitId,
            WorkflowCampaignId,
            ContactId,
            nextStepId.Value,
            Email,
            DateTimeOffset.UtcNow));
    }

    public void Complete()
    {
        if (Status != EnrollmentStatus.Enrolled && Status != EnrollmentStatus.InProgress)
            throw new EnrollmentNotActiveException(Id.Value);

        Status = EnrollmentStatus.Completed;
        CompletedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new EnrollmentCompleted(Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    public void Exit(string reason)
    {
        if (Status == EnrollmentStatus.Completed || Status == EnrollmentStatus.Exited)
            return; // idempotent

        Status = EnrollmentStatus.Exited;
        CompletedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new EnrollmentExited(
            Id.Value, TenantId.Value, reason ?? string.Empty, DateTimeOffset.UtcNow));
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// CampaignResponse — immutable once recorded
// CampaignResponseRecorded → outbox → CRM creates Lead (nurture path)
// ─────────────────────────────────────────────────────────────────────────────

public sealed class CampaignResponse : AggregateRoot<CampaignResponseId>
{
    private CampaignResponse() : base(new CampaignResponseId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public Guid CampaignId { get; private set; }
    public Guid ContactId { get; private set; }
    public ResponseType ResponseType { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset RecordedAt { get; private set; }

    public static CampaignResponse Record(
        TenantId tenantId,
        Guid businessUnitId,
        Guid campaignId,
        Guid contactId,
        ResponseType responseType,
        string? notes = null,
        // Client already knows the campaign name at the point a response is
        // recorded (the picker itself is bound to a name-carrying list) —
        // threading it through here, same as `notes`, keeps
        // CampaignResponseRecorded self-contained without a cross-context
        // lookup from the CRM consumer (ADR-004). Optional/trailing/nullable
        // per rule 5.24 — existing callers that don't pass it keep compiling.
        string? campaignName = null)
    {
        var response = new CampaignResponse
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            CampaignId = campaignId,
            ContactId = contactId,
            ResponseType = responseType,
            Notes = notes,
            RecordedAt = DateTimeOffset.UtcNow
        };

        // Cross-context event — outbox dispatcher publishes to MassTransit.
        // CRM LeadCreatedConsumer creates a Lead from this event (nurture path).
        response.RaiseDomainEvent(new CampaignResponseRecorded(
            response.Id.Value,
            tenantId.Value,
            businessUnitId,
            contactId,
            campaignId,
            responseType.ToString(),
            notes,
            campaignName,
            DateTimeOffset.UtcNow));

        return response;
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// CampaignSendAttempt — Session 2 (Send Engine)
// One row per (SingleSendCampaign, recipient). Queued → Sent | Failed.
//
// Deliberately raises NO domain events. This is purely operational tracking
// data with no cross-context consumer — it exists so CampaignSendWorker can
// resume a batch idempotently after a restart (query existing attempts, skip
// contacts already present) and so the UI can show real send progress. It is
// NOT part of the CampaignOutboxDispatcher whitelist and never will be.
//
// Failure is uniform regardless of cause: a malformed EmailVariant.TemplateId,
// a missing/archived EmailTemplate, or a real SMTP error all land here the
// same way — Failed + ErrorMessage. One bad campaign's misconfiguration never
// throws and kills the rest of a poll cycle's batch.
// ─────────────────────────────────────────────────────────────────────────────

public enum SendAttemptStatus
{
    Queued = 1,
    Sent = 2,
    Failed = 3
}

public sealed class CampaignSendAttempt : AggregateRoot<CampaignSendAttemptId>
{
    private CampaignSendAttempt() : base(new CampaignSendAttemptId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public Guid CampaignId { get; private set; }
    public Guid ContactId { get; private set; }
    public SendAttemptStatus Status { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }
    public string? ErrorMessage { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // NEW — open tracking. OpenedAt is set on first pixel hit, LastOpenedAt
    // on every hit thereafter, OpenCount incremented each time.
    //
    // CAVEAT — this is a loose signal, not ground truth:
    //   - Apple Mail Privacy Protection pre-fetches every image on delivery
    //     regardless of whether the user opens the email, so Apple Mail
    //     recipients will show OpenedAt almost immediately, every time.
    //   - Gmail's image proxy caches the first fetch, so repeat opens by the
    //     same Gmail recipient often will NOT increment OpenCount past 1.
    // Treat OpenCount/OpenedAt as directional, not authoritative.
    public DateTimeOffset? OpenedAt { get; private set; }
    public DateTimeOffset? LastOpenedAt { get; private set; }
    public int OpenCount { get; private set; }

    // NEW — A/B test gap closure. Which variant (VariantA.Label / VariantB.Label)
    // this specific recipient was assigned at attempt-creation time. Null for
    // non-A/B campaigns is possible in principle but ProcessCampaignAsync always
    // sets it (to VariantA.Label) for consistency/debugging even on standard sends.
    public string? VariantLabel { get; private set; }

    public static CampaignSendAttempt Create(
        TenantId tenantId, Guid businessUnitId, Guid campaignId, Guid contactId, string? variantLabel = null) => new()
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            CampaignId = campaignId,
            ContactId = contactId,
            VariantLabel = variantLabel,
            Status = SendAttemptStatus.Queued,
            CreatedAt = DateTimeOffset.UtcNow
        };

    public void MarkSent()
    {
        if (Status != SendAttemptStatus.Queued)
            throw new CampaignDomainException(
                $"Send attempt '{Id}' is not Queued (current: {Status}) — cannot mark Sent.");

        Status = SendAttemptStatus.Sent;
        SentAt = DateTimeOffset.UtcNow;
    }

    public void MarkFailed(string errorMessage)
    {
        if (Status != SendAttemptStatus.Queued)
            throw new CampaignDomainException(
                $"Send attempt '{Id}' is not Queued (current: {Status}) — cannot mark Failed.");

        Status = SendAttemptStatus.Failed;
        ErrorMessage = errorMessage;
        SentAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Records a tracking-pixel hit. Deliberately NOT gated on Status — the
    /// tracking endpoint is hit by an external, unauthenticated request from
    /// the recipient's mail client (or a proxy — see caveats on OpenCount
    /// above), independent of this worker's own Sent/Failed bookkeeping.
    /// Safe to call any number of times; idempotent-safe by design.
    /// </summary>
    public void RecordOpen()
    {
        var now = DateTimeOffset.UtcNow;
        OpenedAt ??= now;
        LastOpenedAt = now;
        OpenCount++;
    }
}