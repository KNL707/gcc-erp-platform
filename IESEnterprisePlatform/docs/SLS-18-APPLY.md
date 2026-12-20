# SLS-18 — Territory routing & SLA aging

**Branch:** `feature/sls-15b-customer-master`  
**Depends:** Sales outbox (Wave 0)

## Package
Full sources: `artifacts/sls-18-territory/`

## Core flow
1. Create `TerritoryAssignmentRule` (country/city/company match → territory + optional owner).
2. `LeadCreated` (enriched with BusinessUnitId/Country/City) → Sales `LeadCreatedTerritoryRoutingConsumer` → `LeadTerritoryAssigned` via Sales outbox.
3. CRM `LeadTerritoryAssignedConsumer` stamps `Lead.SalesTerritoryId` / `OwnerUserId`.
4. `LeadSlaAgingService` marks New leads past SLA hours with `SlaEscalatedAt`.

## Local wire-up still required
- SalesDbContext DbSet + EF config + DI + consumer registration
- Lead aggregate columns + LeadCreated event params + LeadConfiguration
- CRM consumer + hosted SLA service
- Migrations: `AddTerritoryAssignmentRules` (Sales), `AddLeadTerritoryAndSla` (CRM)

See artifact `docs/SLS-18-APPLY.md` for file map.
