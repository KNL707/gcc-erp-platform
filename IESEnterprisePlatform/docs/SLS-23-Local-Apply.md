# SLS-23 — Call-off ledger & guards (local apply)

## Domain already present

Confirm posts consume; Cancel (post-confirm) posts release; over-draw rejected via EnsureCanConsumeAsync.

## This closeout

- Map `SalesOrders.SalesContractId`
- `AssignSalesContractCommand` + `PUT .../assign-contract`
- Balance + expiry-alert endpoints
- ContractWorkspace activate/cancel/balance
- ApiClient methods

## Program.cs

```csharp
app.MapSalesContractEndpoints();
```

## Migration

```powershell
dotnet ef migrations add AddSalesOrderSalesContractId --context SalesDbContext `
  --project src/Engagement/IESEnterprise.SalesManagement `
  --startup-project src/Presentation/IESEnterprise.Api
# ensure Up adds nullable SalesContractId + index on sales.SalesOrders
dotnet ef database update --context SalesDbContext `
  --project src/Engagement/IESEnterprise.SalesManagement `
  --startup-project src/Presentation/IESEnterprise.Api
```

## E2E

1. Customer → Contract (with lines) → Activate  
2. Draft Order → Assign contract  
3. Confirm → remaining decreases  
4. Over-confirm → rejected  
5. Cancel confirmed → remaining restored  
