# FC-4 — Currency & exchange rates (foundations)

Branch: `feature/fc-4-currency-exchange-rates` (from FC-3 tip)

## Pushed

- `ExchangeRate` aggregate (From/To/Rate precision 18,8 / EffectiveDate)
- `TenantReportingCurrency` (one per tenant)
- `ICurrencyConverter` / `CurrencyConverter` — same currency = 1; missing rate throws; inverse pair supported

## Still to do

1. EF configurations + DbSets + DI registration
2. Migration `AddExchangeRates` + RLS on both tables
3. Commands: SetReportingCurrency, UpsertExchangeRate (`Forecast:Configure`)
4. Queries: GetReportingCurrency, ListExchangeRates
5. API + ApiClient
6. Admin UI `/settings/exchange-rates`
7. Unit tests for converter (same, missing, inverse, dated)

## Rules

- Never sum mixed currencies without converting (5.52)
- Null opportunity currency → tenant reporting currency + data-quality count (D8)
- No external rate feed in v1 (manual GCC rates)
