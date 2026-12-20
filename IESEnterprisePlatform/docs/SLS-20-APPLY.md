# SLS-20 — Stage checklists & stall health

**Decision:** static checklist (like `StageDocumentRequirements`), not per-tenant data.

## Delivered
- `StageActivityChecklist` — stage → checklist (`RequiredForAdvance`)
- `GetOpportunityStageAdvisorQuery` — checklist + `OpportunityHealthScorer`
- `StageChecklistAdvanceGuard` — optional enforce (`Crm:StageChecklist:EnforceOnAdvance`, default false)
- `ApiClient.StageAdvisor.cs` + UI snippet in artifacts
- Unit tests `StageActivityChecklistTests`

## Local required
1. Add `StageEnteredAt` on `Opportunity` (set on Create / Advance / Close) + EF + migration `AddOpportunityStageEnteredAt`
2. Map GET `/api/crm/opportunities/{id}/stage-advisor`
3. OpportunityDetail: load advisor; optionally use `StageEnteredAt` for days-in-stage
4. `dotnet test --filter StageActivityChecklistTests`

## Exit
Advisor surfaces checklist; stall visible via health band / days-in-stage.
