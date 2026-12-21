# SLS-27 — Deterministic scoring & MCP tools

**Branch:** `feature/sls-15b-customer-master`  
**Date:** 2026-12-21

## Principle

- Extend `OpportunityHealthScorer` — **no** parallel `crm_score_lead` stack.
- Deterministic only (rule 5.47). No LLM in these tools.
- No UnitCost / MarginPercent (rule 5.53).

## Delivered

- Queries: `GetOpportunityHealthQuery`, `GetOpportunityNextBestActionQuery`
- `NextBestActionAdvisor` pure mapper
- API: `CrmScoringEndpoints` → `/api/crm/opportunities/{id}/health` and `.../next-best-action`
- MCP: `sales_score_opportunity`, `sales_get_next_best_action`
- `McpApiClient.Scoring.cs` (requires `partial` McpApiClient)
- Tests: `NextBestActionAdvisorTests`

## Local

```csharp
app.MapCrmScoringEndpoints();
// McpApiClient must be partial
```

Catalog sync / allowlist as needed for the two new tool names.

## DoD

- [ ] Health endpoint returns score
- [ ] Tests green
- [ ] MCP tools discoverable
