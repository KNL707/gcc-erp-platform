# Local close-out steps

## 1. Pull
```powershell
git pull origin feature/fc-6-forecast-aggregate
```
Resolve `SalesPipelineEntry.cs` with remote if needed (`git checkout --theirs` for that file after stash).

## 2. Event property names
Consumers assume CRM events expose:
- `OpportunityValueChanged`: OpportunityId, TenantId, EstimatedValue, Currency, ExpectedCloseDate
- `OpportunityAssigned`: OpportunityId, TenantId, AssignedToUserId, AssignedToUserName
- `OpportunityWon` / `OpportunityLost`: OccurredAt, EstimatedValue, Currency

If your records use different names (e.g. `OccurredOn`), rename in the consumers.

## 3. Dashboard
Under Sales KPI tiles in `Dashboard.razor`:
```razor
<DashboardPipelineSourceNote OpenDealCount="@_openDealCount" ProjectionOpenCount="@_projectionOpenCount" />
```
Load projection count via `Api.GetPipelineAsync` in the existing load method (see docs/FC-8-Dashboard-Source-Label.md).

## 4. Migration
Run AddPipelineForecastColumns / Manual_AddPipelineForecastColumns.sql.

## 5. Build
Fix any CS0117 on event property names; register MassTransit consumers if not auto-scanned.
