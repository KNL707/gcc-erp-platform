# SLS-17b — Customer merge

**Depends on:** 15B-2, 17a  
**Branch:** `feature/sls-15b-customer-master` only

## Domain (local)
1. `CustomerStatus.Merged = 3`
2. `Customer.MergedIntoCustomerId` (+ EF)
3. `Customer.MarkMergedInto` raises `CustomerMerged` (outbox via `UpdateAsync`)
4. Commands/events/consumers already on branch from this commit

## Migration
```powershell
dotnet ef migrations add AddCustomerMergedInto `
  --context SalesDbContext `
  --project src/Engagement/IESEnterprise.SalesManagement `
  --startup-project src/Presentation/IESEnterprise.Api
```

## DI / bus
```csharp
configurator.AddConsumer<AccountMergedSalesConsumer>(); // 17a
configurator.AddConsumer<CustomerMergedSalesConsumer>(); // 17b
```

## API
`POST /api/sales/customers/merge` body = `MergeCustomersCommand`

## Exit
Loser Status=Merged; Quote/Order CustomerId re-pointed; no orphan commercial FKs.
