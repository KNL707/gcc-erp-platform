using System.Net.Http.Json;

namespace IESEnterprise.Web.Services;

/// <summary>
/// FC-4 / pipeline extras. Requires: public sealed partial class ApiClient in ApiClient.cs
/// If ApiClient is not partial, paste the methods from docs/PASTE-ApiClient-Forecast-Extras.md instead.
/// </summary>
public sealed partial class ApiClient
{
    // ── Sales currency / FX (FC-4) ───────────────────────────────────────────

    public Task<ReportingCurrencyDto?> GetReportingCurrencyAsync(Guid tenantId, CancellationToken ct = default) =>
        GetAsync<ReportingCurrencyDto>($"/api/sales/reporting-currency?tenantId={tenantId}", ct);

    public Task SetReportingCurrencyAsync(SetReportingCurrencyRequest request, CancellationToken ct = default) =>
        PutAsync("/api/sales/reporting-currency", request, ct);

    public Task<IReadOnlyList<ExchangeRateRowDto>?> ListExchangeRatesAsync(Guid tenantId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ExchangeRateRowDto>>($"/api/sales/exchange-rates?tenantId={tenantId}", ct);

    public Task UpsertExchangeRateAsync(UpsertExchangeRateRequest request, CancellationToken ct = default) =>
        PutAsync("/api/sales/exchange-rates", request, ct);
}

public sealed record ReportingCurrencyDto(string CurrencyCode);

public sealed record SetReportingCurrencyRequest(
    Guid TenantId,
    string CurrencyCode,
    Guid? UpdatedByUserId = null);

public sealed record ExchangeRateRowDto(
    string FromCurrency,
    string ToCurrency,
    decimal Rate,
    DateOnly EffectiveDate,
    DateTimeOffset? UpdatedAt = null);

public sealed record UpsertExchangeRateRequest(
    Guid TenantId,
    string FromCurrency,
    string ToCurrency,
    decimal Rate,
    DateOnly EffectiveDate,
    Guid? UpdatedByUserId = null);
