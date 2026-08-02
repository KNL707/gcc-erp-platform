using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

// ── Strongly-typed IDs ────────────────────────────────────────────────────────

public sealed record SalesMethodId(Guid Value)
{
    public static SalesMethodId New() => new(Guid.NewGuid());
}

public sealed record SalesTerritoryId(Guid Value)
{
    public static SalesTerritoryId New() => new(Guid.NewGuid());
}

public sealed record SalesRepresentativeId(Guid Value)
{
    public static SalesRepresentativeId New() => new(Guid.NewGuid());
}

public sealed record QuoteId(Guid Value)
{
    public static QuoteId New() => new(Guid.NewGuid());
}

public sealed record PriceListId(Guid Value)
{
    public static PriceListId New() => new(Guid.NewGuid());
}

public sealed record PipelineEntryId(Guid Value)
{
    public static PipelineEntryId New() => new(Guid.NewGuid());
}

// ── Enumerations ──────────────────────────────────────────────────────────────

public enum QuoteStatus
{
    Draft    = 1,
    Issued   = 2,
    Accepted = 3,
    Rejected = 4,
    Expired  = 5,
}

public enum TerritoryType
{
    Geographic   = 1,
    Industry     = 2,
    AccountBased = 3,
}

public enum CommissionStatus
{
    Pending  = 1,
    Approved = 2,
    Paid     = 3,
}
public enum PriceRuleOperator
{
    Equals,
    NotEquals,
    Contains,
    GreaterThan,
    LessThan
}
public sealed record PriceBookId(Guid Value)
{
    public static PriceBookId New() => new(Guid.NewGuid());
}

public sealed record PriceBookEntryId(Guid Value)
{
    public static PriceBookEntryId New() => new(Guid.NewGuid());
}

public sealed record PriceRuleId(Guid Value)
{
    public static PriceRuleId New() => new(Guid.NewGuid());
}

public sealed record PriceRuleConditionId(Guid Value)
{
    public static PriceRuleConditionId New() => new(Guid.NewGuid());
}

public sealed record DiscountScheduleId(Guid Value)
{
    public static DiscountScheduleId New() => new(Guid.NewGuid());
}

public sealed record DiscountScheduleTierId(Guid Value)
{
    public static DiscountScheduleTierId New() => new(Guid.NewGuid());
}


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


// ── Value Objects ─────────────────────────────────────────────────────────────

public sealed class SegmentSource : ValueObject
{
    public SegmentSourceType SourceType { get; }
    public string ExternalReferenceId { get; }

    // FIXED — this was throwing on every Static List segment (the only
    // working source type today), because External Reference ID has no
    // real meaning for a manually-managed list. It only means something for
    // Dynamic CRM (criteria-based membership), which isn't implemented yet
    // ("coming soon" per the UI's own warning). No longer required for any
    // source type — defaults to empty rather than throwing.
    public SegmentSource(SegmentSourceType sourceType, string? externalReferenceId)
    {
        SourceType = sourceType;
        ExternalReferenceId = string.IsNullOrWhiteSpace(externalReferenceId) ? string.Empty : externalReferenceId;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return SourceType;
        yield return ExternalReferenceId;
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
/// Informational budget VO — no behavioral enforcement in Phase 1.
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