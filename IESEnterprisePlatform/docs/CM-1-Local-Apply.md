# CM-1 — Shared VOs & reference data (Wave A) — local apply

## DbContext

```csharp
public DbSet<PaymentTerm> PaymentTerms => Set<PaymentTerm>();
public DbSet<SalesLookup> SalesLookups => Set<SalesLookup>();
modelBuilder.ApplyConfiguration(new PaymentTermConfiguration());
modelBuilder.ApplyConfiguration(new SalesLookupConfiguration());
```

## Migration

```powershell
dotnet ef migrations add AddPaymentTermsAndSalesLookups --context SalesDbContext `
  --project src/Engagement/IESEnterprise.SalesManagement `
  --startup-project src/Presentation/IESEnterprise.Api
# if empty Up: hand-write sales.PaymentTerms + sales.SalesLookups
dotnet ef database update --context SalesDbContext `
  --project src/Engagement/IESEnterprise.SalesManagement `
  --startup-project src/Presentation/IESEnterprise.Api
```

## Seed

`SalesLookup.SeedDefaults(tenantId)` — CreditClass, Risk, Channel, Tier.

## Next

CM-2 CRM Account profile · CM-4 Customer core expansion
