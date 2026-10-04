using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// FC-4 — dated exchange rate for a currency pair (tenant-scoped).
/// Lookup: most recent EffectiveDate &lt;= as-of; missing rate fails (never silent 1.0).
/// </summary>
public sealed class ExchangeRate
{
    public static readonly string[] GccCurrencies = ["AED", "SAR", "BHD", "USD"];

    public ExchangeRateId Id { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    public string FromCurrency { get; private set; } = null!;
    public string ToCurrency { get; private set; } = null!;
    public decimal Rate { get; private set; }
    public DateOnly EffectiveDate { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid? UpdatedByUserId { get; private set; }

    private ExchangeRate() { }

    public static ExchangeRate Create(
        TenantId tenantId,
        string fromCurrency,
        string toCurrency,
        decimal rate,
        DateOnly effectiveDate,
        Guid? updatedByUserId = null)
    {
        fromCurrency = NormalizeCurrency(fromCurrency);
        toCurrency = NormalizeCurrency(toCurrency);
        if (fromCurrency == toCurrency)
            throw new SalesDomainException("FromCurrency and ToCurrency must differ.");
        if (rate <= 0m)
            throw new SalesDomainException("Rate must be greater than zero.");

        return new ExchangeRate
        {
            Id = ExchangeRateId.New(),
            TenantId = tenantId,
            FromCurrency = fromCurrency,
            ToCurrency = toCurrency,
            Rate = rate,
            EffectiveDate = effectiveDate,
            UpdatedAt = DateTimeOffset.UtcNow,
            UpdatedByUserId = updatedByUserId,
        };
    }

    public void UpdateRate(decimal rate, Guid? updatedByUserId = null)
    {
        if (rate <= 0m)
            throw new SalesDomainException("Rate must be greater than zero.");
        Rate = rate;
        UpdatedAt = DateTimeOffset.UtcNow;
        UpdatedByUserId = updatedByUserId;
    }

    public static string NormalizeCurrency(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new SalesDomainException("Currency code is required.");
        var c = code.Trim().ToUpperInvariant();
        if (c.Length != 3)
            throw new SalesDomainException($"Currency code '{code}' must be ISO 4217 (3 letters).");
        return c;
    }
}
