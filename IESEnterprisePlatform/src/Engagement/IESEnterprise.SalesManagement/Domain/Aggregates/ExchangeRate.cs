using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// SLS-21a — date-effective FX rate (from → to). Latest EffectiveDate ≤ as-of wins.
/// </summary>
public sealed class ExchangeRate : AggregateRoot<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public string FromCurrency { get; private set; } = null!;
    public string ToCurrency { get; private set; } = null!;
    public decimal Rate { get; private set; }
    public DateOnly EffectiveDate { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private ExchangeRate() : base(Guid.NewGuid()) { }

    public static ExchangeRate Create(
        TenantId tenantId,
        string fromCurrency,
        string toCurrency,
        decimal rate,
        DateOnly effectiveDate)
    {
        fromCurrency = NormalizeCcy(fromCurrency);
        toCurrency = NormalizeCcy(toCurrency);
        if (fromCurrency == toCurrency)
            throw new SalesDomainException("From and To currency must differ.");
        if (rate <= 0)
            throw new SalesDomainException("Rate must be positive.");

        return new ExchangeRate
        {
            TenantId = tenantId,
            FromCurrency = fromCurrency,
            ToCurrency = toCurrency,
            Rate = Math.Round(rate, 8),
            EffectiveDate = effectiveDate,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    private static string NormalizeCcy(string ccy)
    {
        if (string.IsNullOrWhiteSpace(ccy) || ccy.Trim().Length != 3)
            throw new SalesDomainException("Currency must be a 3-letter ISO code.");
        return ccy.Trim().ToUpperInvariant();
    }
}
