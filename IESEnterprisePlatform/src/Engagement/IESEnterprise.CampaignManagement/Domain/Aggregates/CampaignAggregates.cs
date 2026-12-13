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

    /// <summary>User | AiAgent | System — null means pre-provenance.</summary>
    public string? ChangeOrigin { get; private set; }

    /// <summary>Chat pending-action id or workflow step id.</summary>
    public Guid? AiCorrelationId { get; private set; }

    /// <summary>Applies AI/system provenance. No-op for null or User origin.</summary>
    public void ApplyProvenance(IESEnterprise.Platform.SharedKernel.Provenance.WriteProvenance? provenance)
    {
        if (provenance is null) return;
        if (provenance.Origin == IESEnterprise.Platform.SharedKernel.Provenance.ChangeOrigin.User)
            return;

        ChangeOrigin = provenance.Origin;
        if (provenance.CorrelationId is Guid cid)
            AiCorrelationId = cid;
    }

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
    ///
    /// Kept as a distinct overload (rather than modifying the tuple shape
    /// in place) so every existing call site building a plain
    /// (Guid, string?) tuple keeps compiling unchanged — a tuple parameter
    /// can't take an optional trailing element the way a normal method
    /// parameter list can, so overloading is the rule-5.24-equivalent move
    /// here.
    /// </summary>
    public void AddMembers(IEnumerable<(Guid ContactId, string? Email)> members) =>
        AddMembers(members.Select(m => (m.ContactId, m.Email, WhatsAppNumber: (string?)null)));

    /// <summary>
    /// WA-4 Part 2 — same as above, additionally capturing each member's
    /// WhatsApp number at add-time (same ADR-004 rationale as Email).
    /// </summary>
    public void AddMembers(IEnumerable<(Guid ContactId, string? Email, string? WhatsAppNumber)> members)
    {
        var toAdd = members
            .Where(m => !_members.Any(existing => existing.ContactId == m.ContactId))
            .ToList();
        if (toAdd.Count == 0) return;

        foreach (var m in toAdd)
            _members.Add(SegmentMember.Create(m.ContactId, m.Email, m.WhatsAppNumber));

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

// WA-4 Part 2 (Productivity Gap Closure Plan, Track 5) — WhatsApp template
// content model. Meta's Cloud API requires a pre-approved message TEMPLATE
// for business-initiated bulk sends — never freeform text (verified against
// Meta's own documentation, not assumed). TemplateName must exactly match an
// already-approved template in the tenant's WhatsApp Business Manager
// account. This platform does NOT validate that match in v1 (no template-
// sync worker exists) — an unapproved or mistyped name simply fails at
// Meta's API when the send worker tries it, surfaced per-recipient the same
// way a bad EmailVariant.TemplateId already fails today (CampaignSendAttempt.
// MarkFailed), not thrown in a way that kills the rest of the batch.
//
// BodyParameters are FIXED values, the SAME for every recipient — this is
// NOT per-contact personalization. This deliberately matches the EXISTING
// Email path's real behavior: nothing in CampaignSendWorker substitutes
// per-recipient values into resolved.HtmlBody today — the identical body
// goes to every recipient. Building WhatsApp-only personalization here
// would invent a capability Email doesn't have, and doing it properly would
// need a cross-context CRM lookup this bounded context's own ADR-004
// boundary doesn't support. If personalization is wanted, it should be
// built for both channels together as its own scoped piece of work — not
// smuggled in as a side effect of this change.
//
// NOTE — was a plain `sealed record` in an earlier pass; converted to
// `sealed class : ValueObject` to match EmailVariant/CampaignBudget/
// SegmentSource's actual established pattern below, rather than being the
// only VO in this bounded context implemented differently. This class-vs-
// record distinction is unrelated to the "requires a primary key" EF crash
// this same change fixes — that was purely a missing OwnsOne() mapping in
// MarketingDBConfigurations.cs, now added.
//
// Same rule 5.14 folder-convention note as CampaignChannel above — this
// belongs in the Domain/ValueObjects file (CampaignValueObjects.cs, where
// EmailVariant/CampaignBudget/SegmentSource actually live), not here. Left
// here temporarily for the same reason: that file was not available when
// this change was made.
public sealed class WhatsAppTemplateVariant : ValueObject
{
    public string TemplateName { get; }
    public string LanguageCode { get; }                    // e.g. "en_US" — required by Meta's template API
    public IReadOnlyList<string> BodyParameters { get; }    // ordered — index 0 → Meta's {{1}}, index 1 → {{2}}, etc.

    public WhatsAppTemplateVariant(string templateName, string languageCode, IReadOnlyList<string> bodyParameters)
    {
        if (string.IsNullOrWhiteSpace(templateName))
            throw new ArgumentException("TemplateName is required.", nameof(templateName));
        if (string.IsNullOrWhiteSpace(languageCode))
            throw new ArgumentException("LanguageCode is required.", nameof(languageCode));

        TemplateName = templateName;
        LanguageCode = languageCode;
        BodyParameters = bodyParameters ?? [];
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return TemplateName;
        yield return LanguageCode;
        foreach (var p in BodyParameters)
            yield return p;
    }
}


public sealed partial class SingleSendCampaign : AggregateRoot<SingleSendCampaignId>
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

    /// <summary>User | AiAgent | System — null means pre-provenance.</summary>
    public string? ChangeOrigin { get; private set; }

    /// <summary>Chat pending-action id or workflow step id.</summary>
    public Guid? AiCorrelationId { get; private set; }

    /// <summary>Applies AI/system provenance. No-op for null or User origin.</summary>
    public void ApplyProvenance(IESEnterprise.Platform.SharedKernel.Provenance.WriteProvenance? provenance)
    {
        if (provenance is null) return;
        if (provenance.Origin == IESEnterprise.Platform.SharedKernel.Provenance.ChangeOrigin.User)
            return;

        ChangeOrigin = provenance.Origin;
        if (provenance.CorrelationId is Guid cid)
            AiCorrelationId = cid;
    }

    // WA-2 — additive, defaults to Email so every existing row/caller is
    // unaffected (rule 5.24). Metadata only in this session — VariantA/B
    // remain EmailVariant-typed regardless of Channel; a WhatsApp-specific
    // content model is explicitly deferred to WA-4/WA-5, not built here.
    public CampaignChannel Channel { get; private set; } = CampaignChannel.Email;

    // WA-4 Part 2 — populated only when Channel == WhatsApp. Null for every
    // Email campaign, existing and new. See WhatsAppTemplateVariant's own
    // doc comment above for the compliance rationale and the deliberate
    // no-personalization scoping decision.
    public WhatsAppTemplateVariant? WhatsAppTemplate { get; private set; }

    // MM-3 — additive, rule 5.24. Nullable, no existing caller breaks.
    public CampaignBudget? Budget { get; private set; }

    // Standard single send
    public static SingleSendCampaign Create(
    TenantId tenantId,
    Guid businessUnitId,
    string name,
    Guid segmentId,
    // Nullable: a WhatsApp campaign has no email variant. Required (enforced
    // below) when channel == Email.
    EmailVariant? variantA,
    // WA-2 — appended at the end, optional, rule 5.24. Existing callers
    // (CreateSingleSendCampaignHandler etc.) keep compiling unchanged.
    CampaignChannel channel = CampaignChannel.Email,
    // WA-4 Part 2 — appended after Channel, optional, rule 5.24.
    // Required IN PRACTICE when channel == WhatsApp — enforced below by
    // a runtime guard, not by the type system, since VariantA remains a
    // required EmailVariant regardless of Channel (see the WA-2 note
    // above about deliberately not touching that shape).
    WhatsAppTemplateVariant? whatsAppTemplate = null,
    // MM-3 — appended last, optional, rule 5.24. CreateSingleSendCampaignHandler
    // and every other existing caller keeps compiling unchanged.
    CampaignBudget? budget = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CampaignDomainException("Campaign name is required.");
        if (channel == CampaignChannel.WhatsApp && whatsAppTemplate is null)
            throw new CampaignDomainException(
                "A WhatsApp template must be provided when Channel is WhatsApp.");
        if (channel == CampaignChannel.Email && variantA is null)
            throw new CampaignDomainException(
                "An email variant (template) must be provided when Channel is Email.");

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
            WhatsAppTemplate = whatsAppTemplate,
            Budget = budget,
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
        CampaignChannel channel = CampaignChannel.Email,
        // MM-3 — same pattern as Create() above.
        CampaignBudget? budget = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CampaignDomainException("Campaign name is required.");
        // WA-4 Part 2 — deliberately NOT supported yet. Meta template A/B
        // testing requires two separately-approved templates; this platform
        // has no concept of a second WhatsApp template variant (only the
        // single WhatsAppTemplate on the standard Create() path). Blocking
        // explicitly rather than silently accepting Channel=WhatsApp here
        // and producing a campaign that can never actually send.
        if (channel == CampaignChannel.WhatsApp)
            throw new CampaignDomainException(
                "A/B testing is not yet supported for WhatsApp campaigns — it would require " +
                "two separately-approved Meta templates, which this platform does not yet model. " +
                "Use a standard (non-A/B) WhatsApp campaign instead.");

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
            Budget = budget,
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
    public void UpdateDetails(string name, DateTimeOffset? scheduledAt, CampaignBudget? budget = null)
    {
        if (Status == SingleSendStatus.Sent || Status == SingleSendStatus.Completed)
            throw new CampaignDomainException(
                $"Cannot update a campaign that has already been sent. Current status: {Status}.");

        if (string.IsNullOrWhiteSpace(name))
            throw new CampaignDomainException("Campaign name cannot be empty.");

        Name = name;
        ScheduledAt = scheduledAt;
        Budget = budget;   // MM-3 — same informational-field pattern as WorkflowCampaign.Budget

        RaiseDomainEvent(new SingleSendCampaignUpdated(Id.Value, TenantId.Value, name, scheduledAt, DateTimeOffset.UtcNow, budget));
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// WorkflowCampaign — Draft → Active → Paused → Completed
// Owns graph definition (steps + transitions) ONLY.
// Per-contact execution state lives in CampaignEnrollment.
// ─────────────────────────────────────────────────────────────────────────────

public sealed partial class WorkflowCampaign : AggregateRoot<WorkflowCampaignId>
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

    /// <summary>User | AiAgent | System — null means pre-provenance.</summary>
    public string? ChangeOrigin { get; private set; }

    /// <summary>Chat pending-action id or workflow step id.</summary>
    public Guid? AiCorrelationId { get; private set; }

    /// <summary>Applies AI/system provenance. No-op for null or User origin.</summary>
    public void ApplyProvenance(IESEnterprise.Platform.SharedKernel.Provenance.WriteProvenance? provenance)
    {
        if (provenance is null) return;
        if (provenance.Origin == IESEnterprise.Platform.SharedKernel.Provenance.ChangeOrigin.User)
            return;

        ChangeOrigin = provenance.Origin;
        if (provenance.CorrelationId is Guid cid)
            AiCorrelationId = cid;
    }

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

    /// <summary>
    /// Removes a step from a Draft campaign. Only Draft is allowed — same guard
    /// as AddStep/AddTransition — so there is no need to handle removing a step
    /// out from under an already-running enrollment.
    /// Cascades: any transition referencing this step as From or To is removed
    /// too, since a dangling transition pointing at a step that no longer
    /// exists would break AdvanceStep() the first time the workflow engine
    /// evaluated it. This is a deliberate design choice (auto-clean rather than
    /// block-until-transitions-removed-by-hand) — reconsider only with a
    /// product decision, not silently.
    /// </summary>
    public void RemoveStep(StepId stepId)
    {
        if (Status != WorkflowStatus.Draft)
            throw new WorkflowCampaignNotDraftException(Id.Value);

        var step = _steps.FirstOrDefault(s => s.Id.Value == stepId.Value)
                   ?? throw new StepNotFoundException(stepId.Value);

        var removedTransitions = _transitions
            .Where(t => t.FromStepId.Value == stepId.Value || t.ToStepId.Value == stepId.Value)
            .ToList();
        foreach (var transition in removedTransitions)
            _transitions.Remove(transition);

        _steps.Remove(step);

        RaiseDomainEvent(new WorkflowStepRemoved(
            Id.Value, TenantId.Value, stepId.Value, removedTransitions.Count, DateTimeOffset.UtcNow));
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

    // WA-4 Part 2 (Productivity Gap Closure Plan, Track 5) — additive,
    // nullable, rule 5.24. Same rationale and same pattern as Email above,
    // and the same fix SegmentMember already got for CampaignSegment —
    // captured once at enroll-time so a future SendWhatsAppMessage step
    // never needs a cross-context CRM lookup either.
    public string? WhatsAppNumber { get; private set; }

    public EnrollmentStatus Status { get; private set; }
    public StepId? CurrentStepId { get; private set; }
    public DateTimeOffset EnrolledAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    public static CampaignEnrollment Create(
        TenantId tenantId, Guid businessUnitId, Guid workflowCampaignId,
        Guid contactId, StepId firstStepId, int order, string? contactEmail = null,
        // WA-4 Part 2 — appended at the end, optional, rule 5.24. Existing
        // callers (EnrollContactHandler etc.) keep compiling unchanged.
        string? contactWhatsAppNumber = null)
    {
        var enrollment = new CampaignEnrollment
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            WorkflowCampaignId = workflowCampaignId,
            ContactId = contactId,
            Email = contactEmail,
            WhatsAppNumber = contactWhatsAppNumber,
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
            DateTimeOffset.UtcNow,
            contactWhatsAppNumber));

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
            DateTimeOffset.UtcNow,
            WhatsAppNumber));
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

    public string? ProviderMessageId { get; private set; }
    public DateTimeOffset? DeliveredAt { get; private set; }
    public DateTimeOffset? ClickedAt { get; private set; }
    public DateTimeOffset? LastClickedAt { get; private set; }
    public int ClickCount { get; private set; }
    public string? LastClickUrl { get; private set; }
    public DateTimeOffset? BouncedAt { get; private set; }
    public string? BounceReason { get; private set; }
    public DateTimeOffset? ComplainedAt { get; private set; }

    // NEW — Workflow tracking gap closure. Both null for a Single Send
    // attempt (unchanged behavior). For a workflow-originated attempt,
    // CampaignId holds the WorkflowCampaignId (already a plain Guid — no
    // type change needed there), StepId identifies which step in a
    // multi-step workflow this send was for, and EnrollmentId ties it back
    // to the specific CampaignEnrollment for cross-referencing from the
    // Enrollments screen. TrackingSyncWorker needs neither — it matches
    // purely by this attempt's own Id via the send_attempt_id tag, so no
    // changes were needed there.
    public Guid? StepId { get; private set; }
    public Guid? EnrollmentId { get; private set; }

    public static CampaignSendAttempt Create(
        TenantId tenantId, Guid businessUnitId, Guid campaignId, Guid contactId, string? variantLabel = null,
        Guid? stepId = null, Guid? enrollmentId = null) => new()
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            CampaignId = campaignId,
            ContactId = contactId,
            VariantLabel = variantLabel,
            StepId = stepId,
            EnrollmentId = enrollmentId,
            Status = SendAttemptStatus.Queued,
            CreatedAt = DateTimeOffset.UtcNow
        };

    public void MarkSent(string? providerMessageId = null)
    {
        if (Status != SendAttemptStatus.Queued)
            throw new CampaignDomainException(
                $"Send attempt '{Id}' is not Queued (current: {Status}) — cannot mark Sent.");

        Status = SendAttemptStatus.Sent;
        SentAt = DateTimeOffset.UtcNow;
        ProviderMessageId = providerMessageId;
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
    public void RecordOpen(DateTimeOffset? at = null)
    {
        var when = at ?? DateTimeOffset.UtcNow;
        if (OpenedAt is null || when < OpenedAt) OpenedAt = when;
        if (LastOpenedAt is null || when > LastOpenedAt) LastOpenedAt = when;
        OpenCount++;
    }

    public void RecordDelivered(DateTimeOffset at) => DeliveredAt ??= at;

    public void RecordClick(DateTimeOffset at, string? url)
    {
        if (ClickedAt is null || at < ClickedAt) ClickedAt = at;
        if (LastClickedAt is null || at > LastClickedAt)
        {
            LastClickedAt = at;
            LastClickUrl = url is { Length: > 2000 } ? url[..2000] : url;
        }
        ClickCount++;
    }

    public void RecordBounce(DateTimeOffset at, string? reason)
    {
        BouncedAt ??= at;
        BounceReason = reason is { Length: > 1000 } ? reason[..1000] : reason;
    }

    public void RecordComplaint(DateTimeOffset at) => ComplainedAt ??= at;
}