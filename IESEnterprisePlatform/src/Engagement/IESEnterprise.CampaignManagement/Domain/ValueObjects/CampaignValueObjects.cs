using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CampaignManagement.Domain.ValueObjects;

// ── Strongly-typed IDs (plain sealed records — no IStronglyTypedId<>) ─────────

public sealed record CampaignSegmentId(Guid Value)
{
    public static CampaignSegmentId New() => new(Guid.NewGuid());
}

public sealed record SingleSendCampaignId(Guid Value)
{
    public static SingleSendCampaignId New() => new(Guid.NewGuid());
}

public sealed record WorkflowCampaignId(Guid Value)
{
    public static WorkflowCampaignId New() => new(Guid.NewGuid());
}

public sealed record CampaignEnrollmentId(Guid Value)
{
    public static CampaignEnrollmentId New() => new(Guid.NewGuid());
}

public sealed record CampaignResponseId(Guid Value)
{
    public static CampaignResponseId New() => new(Guid.NewGuid());
}

public sealed record StepId(Guid Value)
{
    public static StepId New() => new(Guid.NewGuid());
}

public sealed record TransitionId(Guid Value)
{
    public static TransitionId New() => new(Guid.NewGuid());
}

public sealed record CampaignSendAttemptId(Guid Value)
{
    public static CampaignSendAttemptId New() => new(Guid.NewGuid());
}

// ── Value Objects ─────────────────────────────────────────────────────────────

public sealed class SegmentSource : ValueObject
{
    public SegmentSourceType SourceType { get; }
    public string? ExternalReferenceId { get; }

    public SegmentSource(SegmentSourceType sourceType, string? externalReferenceId)
    {
        if (sourceType == SegmentSourceType.DynamicCrm && string.IsNullOrWhiteSpace(externalReferenceId))
            throw new ArgumentException(
                "ExternalReferenceId is required for DynamicCrm segments.", nameof(externalReferenceId));

        // StaticList: ExternalReferenceId has no meaning — membership is manual via SegmentMember.
        SourceType = sourceType;
        ExternalReferenceId = sourceType == SegmentSourceType.StaticList ? null : externalReferenceId;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return SourceType;
        yield return ExternalReferenceId ?? string.Empty;
    }
}

public sealed class EmailVariant : ValueObject
{
    public string TemplateId { get; }
    public decimal SplitRatio { get; }   // 0.0 – 1.0
    public string Label { get; }   // e.g. "Variant A" / "Variant B"

    public EmailVariant(string templateId, decimal splitRatio, string label)
    {
        if (string.IsNullOrWhiteSpace(templateId))
            throw new ArgumentException("TemplateId is required.", nameof(templateId));
        if (splitRatio < 0 || splitRatio > 1)
            throw new ArgumentOutOfRangeException(nameof(splitRatio), "SplitRatio must be 0–1.");
        if (string.IsNullOrWhiteSpace(label))
            throw new ArgumentException("Label is required.", nameof(label));

        TemplateId = templateId;
        SplitRatio = splitRatio;
        Label = label;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return TemplateId;
        yield return SplitRatio;
        yield return Label;
    }
}

/// <summary>
/// Planned campaign budget (Amount + ISO 4217 currency).
/// CAM-BUDGET-0: this remains the planned amount on the campaign aggregate.
/// Behavioural enforcement (soft/hard limits) and spend capture live on
/// CampaignSpendItem + aggregate methods introduced in Phase 1 — see
/// docs/CAM-BUDGET-0-Foundations.md. Until then this VO is still informational.
/// </summary>
public sealed class CampaignBudget : ValueObject
{
    public decimal Amount { get; }
    public string Currency { get; }   // ISO 4217

    public CampaignBudget(decimal amount, string currency)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Budget must be non-negative.");
        if (string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("Currency is required.", nameof(currency));

        Amount = amount;
        Currency = currency.ToUpperInvariant();
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Amount;
        yield return Currency;
    }
}
