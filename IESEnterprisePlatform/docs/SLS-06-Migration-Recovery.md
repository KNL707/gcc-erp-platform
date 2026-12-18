# SLS-06 — Fix PendingModelChangesWarning

## Why update failed

EF compared the **current model** to the **last ModelSnapshot**. Differences:

1. `SalesOrder` / `Commission*` (SLS-06) not in snapshot
2. Quote `BaseCurrencyCode` / `ExchangeRate` and line tax fields (SLS-03) not fully mapped
3. Hand migration `20261217000100_*` has a **minimal Designer** → snapshot never updated

EF Core 10 treats that as `PendingModelChangesWarning` and aborts `database update`.

Decimal warnings = `TaxRate` / `TaxAmount` / `ExchangeRate` need `HasPrecision` on the mapped properties.

## Fix (local)

### A. QuoteLine precision (inside existing `QuoteConfiguration` OwnsMany)

In `SalesConfigurations.cs` → `QuoteConfiguration` → `builder.OwnsMany(x => x.Lines, line => { ... })` add:

```csharp
line.Property(l => l.TaxRate).HasPrecision(9, 4);
line.Property(l => l.TaxJurisdiction).HasMaxLength(100);
line.Property(l => l.TaxVatCategory).HasMaxLength(30);
line.Property(l => l.TaxIsInclusive);
line.Property(l => l.TaxRoundingMethod).HasMaxLength(30);
line.Property(l => l.TaxAmount).HasPrecision(18, 4);
// if TaxSnapshot VO exists as unmapped:
// line.Ignore(l => l.TaxSnapshot);
```

Header fields are applied via `QuoteCurrencyAndTaxConfiguration` (already on branch + SalesDbContext).

### B. Replace incomplete hand migration with a generated one

```powershell
# From IESEnterprisePlatform solution root

# 1) Remove hand-written pair (if still present)
Remove-Item src/Engagement/IESEnterprise.SalesManagement/Infrastructure/Persistence/Migrations/20261217000100_AddSalesOrderAndCommissionSpine.cs -ErrorAction SilentlyContinue
Remove-Item src/Engagement/IESEnterprise.SalesManagement/Infrastructure/Persistence/Migrations/20261217000100_AddSalesOrderAndCommissionSpine.Designer.cs -ErrorAction SilentlyContinue

# 2) Generate full migration (updates ModelSnapshot)
dotnet ef migrations add AddSalesOrderCommissionAndQuoteTax `
  --project src/Engagement/IESEnterprise.SalesManagement `
  --context SalesDbContext

# 3) Apply
dotnet ef database update `
  --project src/Engagement/IESEnterprise.SalesManagement `
  --context SalesDbContext
```

If step 2 still reports nothing to add, the snapshot is already current — only step 3.

If step 2 fails because tables already exist partially, either:

- Drop the partial `sales.SalesOrders` / commission tables in SQL, then update, or
- `dotnet ef migrations script` and apply carefully.

### C. Confirm SalesDbContext

Must include:

```csharp
modelBuilder.ApplyConfiguration(new QuoteConfiguration());
modelBuilder.ApplyConfiguration(new QuoteCurrencyAndTaxConfiguration());
// ...
modelBuilder.ApplyConfiguration(new SalesOrderConfiguration());
modelBuilder.ApplyConfiguration(new CommissionPlanConfiguration());
modelBuilder.ApplyConfiguration(new CommissionRecordConfiguration());
```

(Pulled from branch tip if you already merged those edits.)
