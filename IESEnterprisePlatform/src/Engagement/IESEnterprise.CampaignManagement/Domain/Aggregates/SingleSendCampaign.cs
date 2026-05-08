using IESEnterprise.CampaignManagement.Domain.DomainEvents;
using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CampaignManagement.Domain.Aggregates;

/// <summary>
/// An atomic email campaign sent to a segment in a single dispatch.
/// Supports both a standard single-email send and a fixed-split A/B test.
///
/// State machine: Draft → Scheduled → Sent → Completed
///
/// Invariants:
/// - Name and SegmentId are required.
/// - For A/B campaigns: VariantA and VariantB split ratios must sum to 100.
/// - For standard campaigns: EmailTemplateId is required.
/// - ScheduledAt must be in the future when scheduling.
/// - State transitions are strictly forward — no reverting to Draft.
/// - WinningVariant can only be set after the campaign is Sent.
/// - Once a winner is selected, it is immutable (locks the A/B result).
/// </summary>
public sealed class SingleSendCampaign : AggregateRoot<SingleSendCampaignId>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public CampaignSegmentId SegmentId { get; private set; } = null!;
    public SingleSendStatus Status { get; private set; }
    public bool IsAbTest { get; private set; }
    public CampaignBudget? Budget { get; private set; }
    public DateTimeOffset? ScheduledAt { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastModifiedAt { get; private set; }

    // ── Standard (non-A/B) ────────────────────────────────────────────────────
    /// <summary>Set for standard campaigns. Null for A/B test campaigns.</summary>
    public Guid? EmailTemplateId { get; private set; }

    // ── A/B Test ──────────────────────────────────────────────────────────────
    /// <summary>Variant A — set only when IsAbTest = true.</summary>
    public EmailVariant? VariantA { get; private set; }

    /// <summary>Variant B — set only when IsAbTest = true.</summary>
    public EmailVariant? VariantB { get; private set; }

    /// <summary>
    /// The template ID of the winning variant after manual selection.
    /// Null until SelectWinningVariant is called.
    /// </summary>
    public Guid? WinningVariantTemplateId { get; private set; }

    // EF Core constructor
    private SingleSendCampaign() : base(new SingleSendCampaignId(Guid.NewGuid())) { }

    private SingleSendCampaign(
        SingleSendCampaignId id,
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        string? description,
        CampaignSegmentId segmentId,
        CampaignBudget? budget) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        Name = name;
        Description = description;
        SegmentId = segmentId;
        Budget = budget;
        Status = SingleSendStatus.Draft;
        CreatedAt = DateTimeOffset.UtcNow;
        LastModifiedAt = DateTimeOffset.UtcNow;
    }

    // ── Factory: standard single-email ───────────────────────────────────────

    public static SingleSendCampaign Create(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        CampaignSegmentId segmentId,
        Guid emailTemplateId,
        string? description = null,
        CampaignBudget? budget = null)
    {
        ValidateCommon(name, businessUnitId, segmentId);

        if (emailTemplateId == Guid.Empty)
            throw new CampaignDomainException("EmailTemplateId is required for a standard campaign.");

        var campaign = new SingleSendCampaign(
            SingleSendCampaignId.New(), tenantId, businessUnitId,
            name.Trim(), description?.Trim(), segmentId, budget)
        {
            IsAbTest = false,
            EmailTemplateId = emailTemplateId
        };

        campaign.RaiseDomainEvent(new SingleSendCampaignCreated(
            campaign.Id.Value, tenantId.Value, businessUnitId,
            name, IsAbTest: false, DateTimeOffset.UtcNow));

        return campaign;
    }

    // ── Factory: A/B test ────────────────────────────────────────────────────

    public static SingleSendCampaign CreateAbTest(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        CampaignSegmentId segmentId,
        EmailVariant variantA,
        EmailVariant variantB,
        string? description = null,
        CampaignBudget? budget = null)
    {
        ValidateCommon(name, businessUnitId, segmentId);

        if (variantA.SplitRatio + variantB.SplitRatio != 100)
            throw new CampaignDomainException(
                $"A/B split ratios must sum to 100. Got {variantA.SplitRatio + variantB.SplitRatio}.");

        var campaign = new SingleSendCampaign(
            SingleSendCampaignId.New(), tenantId, businessUnitId,
            name.Trim(), description?.Trim(), segmentId, budget)
        {
            IsAbTest = true,
            VariantA = variantA,
            VariantB = variantB
        };

        campaign.RaiseDomainEvent(new SingleSendCampaignCreated(
            campaign.Id.Value, tenantId.Value, businessUnitId,
            name, IsAbTest: true, DateTimeOffset.UtcNow));

        return campaign;
    }

    // ── State transitions ─────────────────────────────────────────────────────

    public void Schedule(DateTimeOffset scheduledAt)
    {
        GuardStatus(SingleSendStatus.Draft, "schedule");

        if (scheduledAt <= DateTimeOffset.UtcNow)
            throw new CampaignDomainException("ScheduledAt must be a future date/time.");

        ScheduledAt = scheduledAt;
        Status = SingleSendStatus.Scheduled;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new CampaignScheduled(
            Id.Value, TenantId.Value, scheduledAt, DateTimeOffset.UtcNow));
    }

    public void MarkSent()
    {
        GuardStatus(SingleSendStatus.Scheduled, "mark as sent");

        SentAt = DateTimeOffset.UtcNow;
        Status = SingleSendStatus.Sent;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new CampaignSent(
            Id.Value, TenantId.Value, SentAt.Value, DateTimeOffset.UtcNow));
    }

    public void Complete()
    {
        GuardStatus(SingleSendStatus.Sent, "complete");

        Status = SingleSendStatus.Completed;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new SingleSendCampaignCompleted(
            Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Manually selects the winning A/B variant, locking the test result.
    /// Only valid after the campaign has been sent.
    /// </summary>
    public void SelectWinningVariant(Guid winningEmailTemplateId)
    {
        if (!IsAbTest)
            throw new CampaignDomainException("Cannot select a winning variant on a non-A/B campaign.");

        if (Status != SingleSendStatus.Sent && Status != SingleSendStatus.Completed)
            throw new CampaignDomainException("Winning variant can only be selected after the campaign is Sent.");

        if (WinningVariantTemplateId.HasValue)
            throw new CampaignDomainException("A winning variant has already been selected and cannot be changed.");

        var matchesA = VariantA?.EmailTemplateId == winningEmailTemplateId;
        var matchesB = VariantB?.EmailTemplateId == winningEmailTemplateId;

        if (!matchesA && !matchesB)
            throw new CampaignDomainException(
                "The supplied template ID does not match either variant of this A/B test.");

        var winningLabel = matchesA ? VariantA!.Label : VariantB!.Label;
        WinningVariantTemplateId = winningEmailTemplateId;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new WinningVariantSelected(
            Id.Value, TenantId.Value,
            winningEmailTemplateId, winningLabel,
            DateTimeOffset.UtcNow));
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static void ValidateCommon(string name, Guid businessUnitId, CampaignSegmentId segmentId)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new CampaignDomainException("Campaign name is required.");

        if (businessUnitId == Guid.Empty)
            throw new CampaignDomainException("BusinessUnitId is required for a campaign.");

        if (segmentId is null || segmentId.Value == Guid.Empty)
            throw new CampaignDomainException("SegmentId is required for a campaign.");
    }

    private void GuardStatus(SingleSendStatus expected, string operation)
    {
        if (Status != expected)
            throw new CampaignDomainException(
                $"Cannot {operation} a campaign that is in '{Status}' status. Expected '{expected}'.");
    }
}