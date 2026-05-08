using IESEnterprise.CampaignManagement.Domain.Exceptions;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.CampaignManagement.Domain.ValueObjects;

/// <summary>
/// Optional informational budget attached to a campaign.
/// Phase 1: data bag only — no enforcement invariants.
/// </summary>
public sealed class CampaignBudget : ValueObject
{
    public decimal Amount    { get; }
    public string  Currency  { get; }

    public CampaignBudget(decimal amount, string currency)
    {
        if (amount < 0)
            throw new CampaignDomainException("Budget amount cannot be negative.");

        if (string.IsNullOrWhiteSpace(currency))
            throw new CampaignDomainException("Budget currency is required.");

        Amount   = amount;
        Currency = currency.Trim().ToUpperInvariant();
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Amount;
        yield return Currency;
    }
}

/// <summary>
/// One variant in a SingleSendCampaign A/B test.
/// Holds a reference to an external email template and the fixed split ratio.
/// </summary>
public sealed class EmailVariant : ValueObject
{
    /// <summary>External reference to the email template (owned by a Content/Template context).</summary>
    public Guid   EmailTemplateId { get; }

    /// <summary>Percentage of recipients that will receive this variant (0–100).</summary>
    public int    SplitRatio      { get; }

    /// <summary>Display label for the variant (e.g. "Subject Line A").</summary>
    public string Label           { get; }

    public EmailVariant(Guid emailTemplateId, int splitRatio, string label)
    {
        if (emailTemplateId == Guid.Empty)
            throw new CampaignDomainException("EmailTemplateId is required for a variant.");

        if (splitRatio is < 1 or > 99)
            throw new CampaignDomainException("Split ratio must be between 1 and 99.");

        if (string.IsNullOrWhiteSpace(label))
            throw new CampaignDomainException("Variant label is required.");

        EmailTemplateId = emailTemplateId;
        SplitRatio      = splitRatio;
        Label           = label.Trim();
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return EmailTemplateId;
        yield return SplitRatio;
        yield return Label;
    }
}

/// <summary>
/// Describes where the contacts for a segment come from.
/// Either a live CRM segment (DynamicCrm) or a static uploaded list (StaticList).
/// </summary>
public sealed class SegmentSource : ValueObject
{
    public SegmentSourceType SourceType          { get; }

    /// <summary>
    /// For DynamicCrm: the CRM SegmentId.
    /// For StaticList: the storage ListId (blob / file store reference).
    /// </summary>
    public Guid              ExternalReferenceId { get; }

    public SegmentSource(SegmentSourceType sourceType, Guid externalReferenceId)
    {
        if (externalReferenceId == Guid.Empty)
            throw new CampaignDomainException("ExternalReferenceId is required for a segment source.");

        SourceType          = sourceType;
        ExternalReferenceId = externalReferenceId;
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return SourceType;
        yield return ExternalReferenceId;
    }
}
