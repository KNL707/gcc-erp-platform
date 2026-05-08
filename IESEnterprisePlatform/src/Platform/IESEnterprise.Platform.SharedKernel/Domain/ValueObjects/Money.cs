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

    /// <summary>The monetary amount.</summary>
    public decimal Amount { get; }
    public string CurrencyCode { get; init; } = null!;

    /// <summary>The ISO 4217 currency code (e.g. "AED", "SAR", "USD").</summary>
    public string Currency { get; }

    /// <summary>
    /// Initialises a Money value.
    /// </summary>
    /// <param name="amount">The monetary amount. May be negative or zero.</param>
    /// <param name="currency">ISO 4217 currency code. Must be a supported GCC or reporting currency.</param>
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

        Amount = amount;
        Currency = upper;
    }


    /// <summary>Zero amount in the specified currency.</summary>
    public static Money Zero(string currency)
    {
        return new(0m, currency);
    }

    /// <summary>Zero AED — the most common GCC base currency.</summary>
    public static Money ZeroAed => Zero("AED");

    /// <summary>Zero SAR — the KSA base currency.</summary>
    public static Money ZeroSar => Zero("SAR");

    /// <summary>
    /// Adds two Money values. Currencies must match.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when currencies differ.</exception>
    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount + other.Amount, Currency);
    }

    /// <summary>
    /// Subtracts another Money from this. Currencies must match.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when currencies differ.</exception>
    public Money Subtract(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount - other.Amount, Currency);
    }

    /// <summary>Multiplies the amount by a scalar factor.</summary>
    public Money Multiply(decimal factor)
    {
        return new(Amount * factor, Currency);
    }

    /// <summary>Returns true when the amount is greater than zero.</summary>
    public bool IsPositive => Amount > 0m;

    /// <summary>Returns true when the amount is zero.</summary>
    public bool IsZero => Amount == 0m;

    /// <summary>Returns true when the amount is less than zero.</summary>
    public bool IsNegative => Amount < 0m;

    /// <summary>Operator overload for addition. Currencies must match.</summary>
    public static Money operator +(Money left, Money right) => left.Add(right);

    /// <summary>Operator overload for subtraction. Currencies must match.</summary>
    public static Money operator -(Money left, Money right) => left.Subtract(right);

    /// <summary>Operator overload for scalar multiplication.</summary>
    public static Money operator *(Money money, decimal factor) => money.Multiply(factor);

    /// <inheritdoc />
    public override string ToString()
    {
        return $"{Amount:N2} {Currency}";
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
