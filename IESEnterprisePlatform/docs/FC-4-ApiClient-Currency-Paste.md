# FC-4 — paste into ApiClient.cs (Web)

If methods are missing, add near other Sales helpers:

```csharp
// ── Sales currency / FX (FC-4) ───────────────────────────────────────────────

public Task<ReportingCurrencyDto?> GetReportingCurrencyAsync(Guid tenantId, CancellationToken ct = default) =>
    GetAsync<ReportingCurrencyDto>($"/api/sales/reporting-currency?tenantId={tenantId}", ct);

public Task SetReportingCurrencyAsync(SetReportingCurrencyRequest request, CancellationToken ct = default) =>
    PutAsync("/api/sales/reporting-currency", request, ct);

public Task<IReadOnlyList<ExchangeRateRowDto>?> ListExchangeRatesAsync(Guid tenantId, CancellationToken ct = default) =>
    GetAsync<IReadOnlyList<ExchangeRateRowDto>>($"/api/sales/exchange-rates?tenantId={tenantId}", ct);

public Task UpsertExchangeRateAsync(UpsertExchangeRateRequest request, CancellationToken ct = default) =>
    PutAsync("/api/sales/exchange-rates", request, ct);
```

DTOs (same file or near other records):

```csharp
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
```

Wire nav (optional) in MainLayout under Settings:
`/settings/exchange-rates`

Ensure Program.cs has `app.MapSalesCurrencyEndpoints();`.
