# FC-3 wire-up

Branch: `feature/fc-3-stage-probability`

## Program.cs (one line)

After `app.MapSalesEndpoints();`:

```csharp
app.MapSalesStageProbabilityEndpoints(); // FC-3
```

## Apply RLS migration

From solution root:

```powershell
dotnet ef database update AddRlsStageProbabilityConfigs `
  --project src/Engagement/IESEnterprise.SalesManagement/IESEnterprise.SalesManagement.csproj `
  --startup-project src/Presentation/IESEnterprise.Api/IESEnterprise.Api.csproj `
  --context SalesDbContext
```

Or: `dotnet ef database update` (applies all pending).

If EF does not discover the hand-added migration class (no Designer), run the SQL directly:

```sql
ALTER SECURITY POLICY sales.TenantAccessPolicy
ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.StageProbabilityConfigs,
ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.StageProbabilityConfigs AFTER INSERT,
ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.StageProbabilityConfigs AFTER UPDATE;
```

Then insert history row only if you use EF history for tracking (optional when applying SQL by hand).

## API

| Method | Path | Body / query |
|--------|------|----------------|
| GET | `/api/sales/stage-probabilities?tenantId=&businessUnitId=` | |
| PUT | `/api/sales/stage-probabilities` | `{ tenantId, stage, probabilityPercent, isApproved, businessUnitId?, updatedByUserId? }` |
| POST | `/api/sales/stage-probabilities/recompute` | `{ tenantId, businessUnitId? }` → `{ updatedCount }` |

## Still open

- ApiClient methods
- Admin UI `/settings/stage-probabilities`
- Seed permission `Forecast:Configure`
