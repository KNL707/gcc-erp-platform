# SLS-06 Local Apply — SalesOrder & Commission spine (ADR-023)

## CS0311 fix

`CreateSalesOrderFromAcceptedQuoteCommand` is now **`ICommand`** (returns **`Unit`**), same as Confirm/Cancel. Do not use `ICommandHandler<, CreateSalesOrderResult>`.

## Migration Designer

Hand migration includes a **minimal** `.Designer.cs` so the type is recognized.

**Recommended after SalesDbContext DbSets are registered:**

```bash
# Optional: delete the hand-written pair if you want a full snapshot
# then:
dotnet ef migrations add AddSalesOrderAndCommissionSpine `
  --project src/Engagement/IESEnterprise.SalesManagement `
  --context SalesDbContext

dotnet ef database update `
  --project src/Engagement/IESEnterprise.SalesManagement `
  --context SalesDbContext
```

If tables already exist from the hand migration, either skip regenerate or remove tables first.

## Required local edits (snippets)

### 1. SalesDbContext — DbSets + ApplyConfiguration

```csharp
public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();
public DbSet<CommissionPlan> CommissionPlans => Set<CommissionPlan>();
public DbSet<CommissionRecord> CommissionRecords => Set<CommissionRecord>();

// in OnModelCreating:
modelBuilder.ApplyConfiguration(new SalesOrderConfiguration());
modelBuilder.ApplyConfiguration(new CommissionPlanConfiguration());
modelBuilder.ApplyConfiguration(new CommissionRecordConfiguration());
```

### 2. DI (`SalesManagementExtensions`)

```csharp
services.AddScoped<ISalesOrderRepository, SqlServerSalesOrderRepository>();
services.AddScoped<ICommissionPlanRepository, SqlServerCommissionPlanRepository>();
services.AddScoped<ICommissionRecordRepository, SqlServerCommissionRecordRepository>();
```

### 3. Permissions seed

- `SalesOrder:Create`
- `SalesOrder:Confirm`
- `SalesOrder:Cancel`

## Deferred

API endpoints, commission consumers, document numbering, outbox, RLS.
