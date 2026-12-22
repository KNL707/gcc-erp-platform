# CM-6 + credit-hold confirm location

## ConfirmSalesOrderCommandHandler

`Application/Commands/SalesOrderCommands.cs` — after loading customer:

```csharp
customer.EnsureNotBlockedForConfirm();
customer.EnsureNotOnCreditHoldForConfirm(); // CM-5 — already on branch
```

## CM-6 migration

```powershell
dotnet ef migrations add AddCustomerTaxProfileCm6 --context SalesDbContext `
  --project src/Engagement/IESEnterprise.SalesManagement `
  --startup-project src/Presentation/IESEnterprise.Api
```

DbSets + ApplyConfiguration for tax tables; seed Customer:ManageTax.
