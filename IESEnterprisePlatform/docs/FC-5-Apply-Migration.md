# FC-5 — Apply TerritoryAccountAssignments + SalesQuotas

Prefer scaffolding so the model snapshot stays in sync (same lesson as FC-4):

```powershell
cd "D:\Intelligent Design\IESEnterprisePlatform"

dotnet ef migrations add AddTerritoryAssignmentsAndQuotas `
  --project "src\Engagement\IESEnterprise.SalesManagement\IESEnterprise.SalesManagement.csproj" `
  --startup-project "src\Presentation\IESEnterprise.Api\IESEnterprise.Api.csproj" `
  --context SalesDbContext `
  --output-dir "Infrastructure\Persistence\Migrations"
```

Open the generated migration. **Remove any operations for tables that already exist**
(StageProbabilityConfigs, ExchangeRates, TenantReportingCurrencies, etc.).
Keep only CreateTable/CreateIndex for:

- `sales.TerritoryAccountAssignments`
- `sales.SalesQuotas`

Then:

```powershell
dotnet ef database update `
  --project "src\Engagement\IESEnterprise.SalesManagement\IESEnterprise.SalesManagement.csproj" `
  --startup-project "src\Presentation\IESEnterprise.Api\IESEnterprise.Api.csproj" `
  --context SalesDbContext
```

## Expected columns

**TerritoryAccountAssignments:** Id, TenantId, TerritoryId, AccountId, EffectiveFrom, EffectiveTo, UpdatedAt, UpdatedByUserId  
**SalesQuotas:** Id, TenantId, SubjectType (string), SubjectId, PeriodType (string), PeriodStart, Currency, Amount decimal(18,2), UpdatedAt, UpdatedByUserId  
Unique index: `(TenantId, SubjectType, SubjectId, PeriodType, PeriodStart)`

## RLS after tables exist

```sql
ALTER SECURITY POLICY sales.TenantAccessPolicy
ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.TerritoryAccountAssignments,
ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.TerritoryAccountAssignments AFTER INSERT,
ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.TerritoryAccountAssignments AFTER UPDATE;

ALTER SECURITY POLICY sales.TenantAccessPolicy
ADD FILTER PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesQuotas,
ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesQuotas AFTER INSERT,
ADD BLOCK PREDICATE sales.fn_TenantAccessPredicate(TenantId) ON sales.SalesQuotas AFTER UPDATE;
```
