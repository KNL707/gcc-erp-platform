# SLS-21c — Pipeline reconcile + forecast rollup

**Decision 5:** Event-fed `SalesPipelineEntry` + idempotent reconcile vs CRM snapshots.

## Pack
`artifacts/sls-21c-reconcile/` — services, commands, ApiClient, SalesForecast.razor snippet.

## DI
`AddScoped<PipelineReconcileService>()`, `AddScoped<ForecastRollupService>()`

## Endpoints
- `POST /api/sales/pipeline/reconcile`
- `GET /api/sales/forecast/rollup`

## Exit
Reconcile re-run safe; rollup explainable from projection + adjustments.
