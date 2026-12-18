using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

/// <summary>VAT category for line-level tax snapshots (ADR-022).</summary>
public enum VatCategory
{
    Standard = 1,
    ZeroRated = 2,
    Exempt = 3,
    OutOfScope = 4,
}

/// <summary>How VAT was rounded when the snapshot was taken.</summary>
public enum TaxRoundingMethod
{
    LineLevel = 1,
    DocumentLevel = 2,
}

/// <summary>
/// Immutable per-line VAT metadata captured at transaction time (Rule 5.50 / ADR-022).
/// Never recompute historical tax from live configuration tables.
/// </summary>
public sealed class TaxSnapshot : ValueObject
{
    public decimal Rate { get; }
    public string Jurisdiction { get; }
    public VatCategory VatCategory { get; }
    public bool IsTaxInclusive { get; }
    public TaxRoundingMethod RoundingMethod { get; }
    public decimal TaxAmount { get; }

    private TaxSnapshot() { Jurisdiction = string.Empty; }

    public TaxSnapshot(
        decimal rate,
        string jurisdiction,
        VatCategory vatCategory,
        bool isTaxInclusive,
        TaxRoundingMethod roundingMethod,
        decimal taxAmount,
        string? currencyCodeForScale = null)
    {
        if (rate < 0m || rate > 100m)
            throw new ArgumentOutOfRangeException(nameof(rate), "Tax rate must be between 0 and 100.");
        if (string.IsNullOrWhiteSpace(jurisdiction))
            throw new ArgumentException("Jurisdiction is required.", nameof(jurisdiction));
        if (taxAmount < 0m)
            throw new ArgumentOutOfRangeException(nameof(taxAmount), "Tax amount cannot be negative.");

        Rate = rate;
        Jurisdiction = jurisdiction.Trim();
        VatCategory = vatCategory;
        IsTaxInclusive = isTaxInclusive;
        RoundingMethod = roundingMethod;
        TaxAmount = currencyCodeForScale is null
            ? taxAmount
            : Money.RoundForCurrency(taxAmount, currencyCodeForScale);
    }

    /// <summary>
    /// Computes tax amount from a net line total using the given rate and currency scale.
    /// Example: 10.000 BHD at 10% → 1.000 BHD; 100.00 AED at 5% → 5.00 AED.
    /// </summary>
    public static TaxSnapshot FromNet(
        decimal netLineTotal,
        decimal ratePercent,
        string jurisdiction,
        string currencyCode,
        VatCategory vatCategory = VatCategory.Standard,
        TaxRoundingMethod roundingMethod = TaxRoundingMethod.LineLevel,
        bool isTaxInclusive = false)
    {
        var tax = Money.RoundForCurrency(netLineTotal * (ratePercent / 100m), currencyCode);
        return new TaxSnapshot(
            ratePercent,
            jurisdiction,
            vatCategory,
            isTaxInclusive,
            roundingMethod,
            tax,
            currencyCode);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Rate;
        yield return Jurisdiction;
        yield return VatCategory;
        yield return IsTaxInclusive;
        yield return RoundingMethod;
        yield return TaxAmount;
    }
}
