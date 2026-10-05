# FC-5 — Territory assignment & quota (foundations)

Branch: `feature/fc-5-territory-quota` (from FC-4 tip)

## Pushed

- `TerritoryAccountAssignment` — Assign / EndAssignment; overlap helper
- `SalesQuota` — User|Territory × Month|Quarter; period start normalized
- Value objects + enums: `QuotaSubjectType`, `QuotaPeriodType`

## Still to do

1. EF config + DbSets + repositories + DI
2. Migration + RLS
3. Commands (assign / end / bulk assign / set quota) + queries (territory for account, list quotas, quota mismatch warning)
4. API + ApiClient
5. UI: territory Accounts panel + `/sales/quotas`

## Rules

- No TerritoryId on CRM Account (ADR-004)
- Unassigned accounts forecast as "Unassigned" — never dropped
- Never sum user quotas with territory quotas (5.53)
