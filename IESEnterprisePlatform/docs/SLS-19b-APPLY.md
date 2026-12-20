# SLS-19b — Competitors + Opportunity UI tabs

**Depends:** 19a  
**Branch:** `feature/sls-15b-customer-master`

## Domain
- `Competitor` catalog (tenant + BU)
- `OpportunityCompetitor` link (Strength / Outcome via explicit string converters)

## Local
1. Copy from `artifacts/sls-19b-competitors/` (commands, queries, ApiClient, tab snippet)
2. CrmDbContext DbSets + ApplyConfiguration
3. Migration `AddCompetitorsAndOpportunityLinks`
4. Endpoints snippet + `ApiClient.OpportunityRevenue.cs`
5. Insert tabs into `OpportunityDetail.razor` (Lines, Revenue split, Schedule, Competitors)

## Exit
Tabs render and save without breaking existing Overview/Documents/History/Activity.
