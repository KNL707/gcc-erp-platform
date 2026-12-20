# SLS-19a — Opportunity lines, revenue splits, schedule

**Branch:** `feature/sls-15b-customer-master`  
**Constraint:** No CRM → Sales project reference. `ProductId` is Guid + price snapshot only.

## Package
`artifacts/sls-19a-opportunity-revenue/` — domain, EF configs, commands, queries, unit tests.

## Domain
- `OpportunityLine` — description, qty, unit price snapshot, currency, ProductId?, sort order
- `OpportunityRevenueSplit` — user + percent; **EnsureValidSet** requires total 100%
- `OpportunityRevenueScheduleEntry` — date + amount (+ optional line link)

## Local wire-up
1. Copy configs/commands/queries from artifacts
2. CrmDbContext DbSets + ApplyConfiguration (see APPLY map)
3. Migration `AddOpportunityRevenueTables`
4. Map API routes under CRM opportunities group
5. `dotnet test --filter OpportunityRevenueSplitTests`

## Exit
Unit tests green; GET revenue returns lines/splits/schedule.
