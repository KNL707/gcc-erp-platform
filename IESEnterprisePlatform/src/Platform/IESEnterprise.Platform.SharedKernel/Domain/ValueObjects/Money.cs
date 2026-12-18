namespace IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

/// <summary>
/// Represents a monetary amount with an explicit currency.
/// Used throughout the platform wherever money is expressed.
///
/// Supported GCC currencies: AED, SAR, BHD, KWD, OMR, QAR, USD, EUR.
/// The currency code is enforced at construction time.
///
/// Rules:
/// - Amount is always stored with full decimal precision (never float/double)
/// - Per-currency minor-unit scale is enforced (Rule 5.49 / ADR-022):
///   3 decimal places for BHD, KWD, OMR; 2 for AED, SAR, QAR, USD, EUR, GBP, JPY, CNY
/// - Arithmetic between different currencies is forbidden — use a currency converter
/// - Negative amounts are permitted (for credit notes, adjustments)
/// - Zero is permitted (for free items, waived charges)
/// </summary>
public sealed record Money
{
    // GCC + major reporting currencies
    private static readonly HashSet<string> SupportedCurrencies =
    [
        "AED", "SAR", "BHD", "KWD", "OMR", "QAR",   // GCC
        "USD", "EUR", "GBP", "JPY", "CNY"              // Major reporting
    ];

    /// <summary>Minor-unit scale map (Rule 5.49).</summary>
    private static readonly Dictionary<string, int> CurrencyScales = new(StringComparer.Ordinal)
    {
        ["BHD"] = 3,
        ["KWD"] = 3,
        ["OMR"] = 3,
        ["AED"] = 2,
        ["SAR"] = 2,
        ["QAR"] = 2,
        ["USD"] = 2,
        ["EUR"] = 2,
        ["GBP"] = 2,
        ["JPY"] = 0,
        ["CNY"] = 2,
    };

    /// <summary>The monetary amount (rounded to currency scale).</summary>
    public decimal Amount { get; }

    /// <summary>Alias kept for older call sites; same as <see cref="Currency"/>.</summary>
    public string CurrencyCode => Currency;

    /// <summary>The ISO 4217 currency code (e.g. "AED", "SAR", "USD").</summary>
    public string Currency { get; }

    /// <summary>
    /// Initialises a Money value, rounding <paramref name="amount"/> to the currency's minor-unit scale.
    /// </summary>
    public Money(decimal amount, string currency)
    {
        if (string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("Currency code is required.", nameof(currency));

        var upper = currency.ToUpperInvariant().Trim();

        if (!SupportedCurrencies.Contains(upper))
            throw new ArgumentException(
                $"Currency '{currency}' is not supported. " +
                $"Supported currencies: {string.Join(", ", SupportedCurrencies)}",
                nameof(currency));

        var scale = ScaleFor(upper);
        Amount = Round(amount, scale);
        Currency = upper;
    }

    /// <summary>Returns the minor-unit scale for a supported currency (Rule 5.49).</summary>
    public static int ScaleFor(string currency)
    {
        if (string.IsNullOrWhiteSpace(currency))
            throw new ArgumentException("Currency code is required.", nameof(currency));

        var upper = currency.ToUpperInvariant().Trim();
        if (!CurrencyScales.TryGetValue(upper, out var scale))
            throw new ArgumentException(
                $"Currency '{currency}' is not supported for scale lookup.",
                nameof(currency));
        return scale;
    }

    /// <summary>Rounds using <see cref="MidpointRounding.AwayFromZero"/> at the given scale.</summary>
    public static decimal Round(decimal amount, int scale) =>
        Math.Round(amount, scale, MidpointRounding.AwayFromZero);

    /// <summary>Rounds <paramref name="amount"/> to the currency's scale without constructing Money.</summary>
    public static decimal RoundForCurrency(decimal amount, string currency) =>
        Round(amount, ScaleFor(currency));

    public static Money Zero(string currency) => new(0m, currency);

    public static Money ZeroAed => Zero("AED");

    public static Money ZeroSar => Zero("SAR");

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount + other.Amount, Currency);
    }

    public Money Subtract(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount - other.Amount, Currency);
    }

    public Money Multiply(decimal factor) => new(Amount * factor, Currency);

    public bool IsPositive => Amount > 0m;
    public bool IsZero => Amount == 0m;
    public bool IsNegative => Amount < 0m;

    public static Money operator +(Money left, Money right) => left.Add(right);
    public static Money operator -(Money left, Money right) => left.Subtract(right);
    public static Money operator *(Money money, decimal factor) => money.Multiply(factor);

    public override string ToString()
    {
        var scale = ScaleFor(Currency);
        return string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{Amount.ToString("F" + scale, System.Globalization.CultureInfo.InvariantCulture)} {Currency}");
    }

    private void EnsureSameCurrency(Money other)
    {
        if (!string.Equals(Currency, other.Currency, StringComparison.Ordinal))
            throw new InvalidOperationException(
                $"Cannot perform arithmetic between different currencies: " +
                $"'{Currency}' and '{other.Currency}'. " +
                $"Use a currency converter before arithmetic.");
    }
}
