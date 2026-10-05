# FC-5 API wire-up

## Program.cs (one line)

After `app.MapSalesEndpoints();`:

```csharp
app.MapSalesTerritoryQuotaEndpoints(); // FC-5
```

## Routes

| Method | Path |
|--------|------|
| GET | `/api/sales/territories/{territoryId}/accounts?tenantId=` |
| POST | `/api/sales/territories/{territoryId}/accounts` |
| POST | `/api/sales/territories/{territoryId}/accounts/bulk` |
| PUT | `/api/sales/territory-assignments/{assignmentId}/end` |
| GET | `/api/sales/accounts/{accountId}/territory?tenantId=&asOf=` |
| GET | `/api/sales/quotas?tenantId=&periodType=&periodStart=` |
| PUT | `/api/sales/quotas` |
| GET | `/api/sales/quotas/mismatch-warnings?tenantId=&periodStart=&periodType=` |

Checkout commands/queries if CS0246:

```powershell
git checkout origin/feature/fc-5-territory-quota -- `
  src/Engagement/IESEnterprise.SalesManagement/Application/Commands/TerritoryQuotaCommands.cs `
  src/Engagement/IESEnterprise.SalesManagement/Application/Queries/TerritoryQuotaQueries.cs `
  src/Presentation/IESEnterprise.Api/Endpoints/SalesTerritoryQuotaEndpoints.cs
```
