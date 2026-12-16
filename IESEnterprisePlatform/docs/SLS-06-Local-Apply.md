# SLS-06 Local Apply — SalesOrder & Commission spine (ADR-023)

## Pushed on branch

| Area | Path |
|---|---|
| Domain | `SalesOrder.cs`, `CommissionPlan.cs`, `CommissionRecord.cs`, `SalesOrderValueObjects.cs`, `SalesOrderDomainEvents.cs` |
| EF | `SalesOrderAndCommissionConfigurations.cs` |
| Repos | `SalesOrderRepositories.cs` + `SqlServerSalesOrderRepositories.cs` |
| Commands | `SalesOrderCommands.cs` (Create / Confirm / Cancel) |
| Migration | `20261217000100_AddSalesOrderAndCommissionSpine.cs` |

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

### 3. Migration

```bash
dotnet ef database update --project src/Engagement/IESEnterprise.SalesManagement --context SalesDbContext
```

Or apply `AddSalesOrderAndCommissionSpine` SQL against schema `sales`.

### 4. Permissions seed (when you seed roles)

- `SalesOrder:Create`
- `SalesOrder:Confirm`
- `SalesOrder:Cancel`

### 5. Not in this session (later)

- API endpoints for create/confirm/cancel
- MassTransit consumer: `SalesOrderConfirmed` → create `CommissionRecord`
- MassTransit consumer: `SalesOrderCancelled` → `AppendClawback`
- DocumentNumbering for `OrderNumber`
- Outbox dispatch after SaveChanges (ADR-004)
- RLS policies on new tables

## Domain notes

- `CreateFromAcceptedQuote` only copies **top-level** quote lines (bundle children excluded — same as quote total).
- Tax columns copied from QuoteLine snapshot fields.
- Confirm raises `SalesOrderConfirmed`; Cancel after Confirm raises `SalesOrderCancelled`.
- Clawbacks **append** negative `CommissionLine`s; never mutate earnings.
