using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>SLS-03 / ADR-022 — tax snapshot + currency context partial members.</summary>
public sealed partial class QuoteLine
{
    /// <summary>Immutable VAT snapshot fields at write time (Rule 5.50). Null until tax is applied.</summary>
    public decimal? TaxRate { get; private set; }
    public string? TaxJurisdiction { get; private set; }
    public VatCategory? TaxVatCategory { get; private set; }
    public bool? TaxIsInclusive { get; private set; }
    public TaxRoundingMethod? TaxRoundingMethod { get; private set; }
    public decimal? TaxAmount { get; private set; }

    /// <summary>Domain view of persisted tax columns.</summary>
    public TaxSnapshot? TaxSnapshot =>
        TaxRate is null || TaxJurisdiction is null || TaxVatCategory is null
            || TaxIsInclusive is null || TaxRoundingMethod is null || TaxAmount is null
            ? null
            : new TaxSnapshot(
                TaxRate.Value, TaxJurisdiction, TaxVatCategory.Value,
                TaxIsInclusive.Value, TaxRoundingMethod.Value, TaxAmount.Value);

    internal void ApplyTaxSnapshot(TaxSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        TaxRate = snapshot.Rate;
        TaxJurisdiction = snapshot.Jurisdiction;
        TaxVatCategory = snapshot.VatCategory;
        TaxIsInclusive = snapshot.IsTaxInclusive;
        TaxRoundingMethod = snapshot.RoundingMethod;
        TaxAmount = snapshot.TaxAmount;
    }
}

public sealed partial class Quote
{
    /// <summary>ISO 4217 quote currency (ADR-022). Nullable for legacy quotes.</summary>
    public string? BaseCurrencyCode { get; private set; }

    /// <summary>FX rate at write time. Nullable until set.</summary>
    public decimal? ExchangeRate { get; private set; }

    /// <summary>Sets quote currency and optional FX rate. Draft only.</summary>
    public void SetCurrencyContext(string baseCurrencyCode, decimal? exchangeRate = null)
    {
        EnsureEditable();
        if (string.IsNullOrWhiteSpace(baseCurrencyCode))
            throw new ArgumentException("Base currency code is required.", nameof(baseCurrencyCode));
        var upper = baseCurrencyCode.Trim().ToUpperInvariant();
        _ = Money.ScaleFor(upper);
        if (exchangeRate is < 0)
            throw new ArgumentOutOfRangeException(nameof(exchangeRate), "Exchange rate cannot be negative.");
        BaseCurrencyCode = upper;
        ExchangeRate = exchangeRate;
    }
}
