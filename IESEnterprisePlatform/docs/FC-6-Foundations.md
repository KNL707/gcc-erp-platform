# FC-6 — Forecast aggregate & snapshots (foundations)

Branch: `feature/fc-6-forecast-aggregate` (from FC-5 tip)

## Dependency readiness

| Dependency | Status |
|------------|--------|
| FC-3 Stage probability | Done |
| FC-4 Currency converter | Mostly done |
| FC-5 Territory resolver | Done |
| **FC-2 Pipeline enrichment** | **Not done** — needs `ExpectedCloseDate`, `OwnerUserId`, `Currency`, `ValueAtClose` / `CurrencyAtClose`, `ClosedAt` on `SalesPipelineEntry` for draft population + closed-won derivation |

FC-6 domain can ship without FC-2; **CreateOrGetDraft / Submit snapshot fill** need FC-2 fields (or temporary nulls with explicit data-quality counts).

## Pushed

- `ForecastPeriod` (Open / Locked)
- `ForecastSubmission` (Draft / Submitted / Reopened)
- `ForecastLine` (own table; snapshot fields; manager override with reason)

## Still to do

1. EF + migration + RLS (ForecastLine carries TenantId)
2. Commands: CreateOrGetDraft, SetLineCategory, Submit, Override, Reopen, LockPeriod
3. Wire currency + territory + probability at submit
4. Events + permission seeds
5. Prefer completing **FC-2** before full submit path

## Rules

- 5.51 Snapshot immutable after submit
- 5.35 ForecastLine is not an owned collection
- Locked period rejects all write commands
- Closed-won is derived from IsWon + ClosedAt in period — not a submitted line
