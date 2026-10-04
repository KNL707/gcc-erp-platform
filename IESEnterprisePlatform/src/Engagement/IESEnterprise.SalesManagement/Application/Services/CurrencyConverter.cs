using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;

namespace IESEnterprise.SalesManagement.Application.Services;

/// <summary>
/// FC-4 — pure conversion over a provided rate list (or repository-backed list).
/// Same-currency → rate 1. Missing rate → throws (never silent 1.0).
/// </summary>
public interface ICurrencyConverter
{
    CurrencyConversionResult Convert(
        decimal amount,
        string fromCurrency,
        string toCurrency,
        DateOnly asOf,
        IReadOnlyList<ExchangeRateSnapshot> rates);
}

public sealed record ExchangeRateSnapshot(
    string FromCurrency,
    string ToCurrency,
    decimal Rate,
    DateOnly EffectiveDate);

public sealed record CurrencyConversionResult(
    decimal ConvertedAmount,
    decimal RateUsed,
    DateOnly? RateDate);

public sealed class CurrencyConverter : ICurrencyConverter
{
    public CurrencyConversionResult Convert(
        decimal amount,
        string fromCurrency,
        string toCurrency,
        DateOnly asOf,
        IReadOnlyList<ExchangeRateSnapshot> rates)
    {
        var from = ExchangeRate.NormalizeCurrency(fromCurrency);
        var to = ExchangeRate.NormalizeCurrency(toCurrency);

        if (from == to)
            return new CurrencyConversionResult(amount, 1m, null);

        var direct = rates
            .Where(r => r.FromCurrency == from && r.ToCurrency == to && r.EffectiveDate <= asOf)
            .OrderByDescending(r => r.EffectiveDate)
            .FirstOrDefault();

        if (direct is not null)
            return new CurrencyConversionResult(amount * direct.Rate, direct.Rate, direct.EffectiveDate);

        var inverse = rates
            .Where(r => r.FromCurrency == to && r.ToCurrency == from && r.EffectiveDate <= asOf)
            .OrderByDescending(r => r.EffectiveDate)
            .FirstOrDefault();

        if (inverse is not null)
        {
            var invRate = 1m / inverse.Rate;
            return new CurrencyConversionResult(amount * invRate, invRate, inverse.EffectiveDate);
        }

        throw new SalesDomainException(
            $"No exchange rate found for {from}→{to} on or before {asOf:yyyy-MM-dd}. " +
            "Add a rate under Settings → Exchange rates. Conversion never assumes 1.0.");
    }
}
