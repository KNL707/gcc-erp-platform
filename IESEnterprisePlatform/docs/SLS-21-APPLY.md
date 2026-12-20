# SLS-21 — Rates, probability, periods + quota/forecast spine

**Decision (21a):** Tenant fiscal settings (start month), not full AccountingCalendar.

## On branch / artifacts
Domain: ExchangeRate, StageProbabilitySetting, TenantFiscalSettings, SalesQuotaPlan, QuotaAllocation, SalesForecast, ForecastAdjustment
Full pack: `artifacts/sls-21-forecast/` (EF, commands/queries, tests)

## Wire-up
1. SalesDbContext DbSets + configs from Persistence/Sls21Configurations.cs
2. Migration `AddForecastFoundation`
3. Commands/queries from Application/Sls21aQueriesAndCommands.cs
4. `dotnet test --filter FiscalPeriodCalculatorTests`

## Exit 21a
Rate-on-date; probabilities listable; this-quarter bounds.

## 21b exit
Quota plan + allocation + forecast adjustment round-trip (commands can follow same pattern).

## 21c next
Reconcile job + rollups; unify SalesForecast.razor.
