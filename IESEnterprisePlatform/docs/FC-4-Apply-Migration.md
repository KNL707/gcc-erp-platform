# FC-4 — Apply ExchangeRates migration

From solution root:

```powershell
cd "D:\Intelligent Design\IESEnterprisePlatform"

dotnet ef database update AddExchangeRatesAndReportingCurrency `
  --project "src\Engagement\IESEnterprise.SalesManagement\IESEnterprise.SalesManagement.csproj" `
  --startup-project "src\Presentation\IESEnterprise.Api\IESEnterprise.Api.csproj" `
  --context SalesDbContext

dotnet ef database update AddRlsExchangeRatesAndReportingCurrency `
  --project "src\Engagement\IESEnterprise.SalesManagement\IESEnterprise.SalesManagement.csproj" `
  --startup-project "src\Presentation\IESEnterprise.Api\IESEnterprise.Api.csproj" `
  --context SalesDbContext
```

Or apply all pending:

```powershell
dotnet ef database update `
  --project "src\Engagement\IESEnterprise.SalesManagement\IESEnterprise.SalesManagement.csproj" `
  --startup-project "src\Presentation\IESEnterprise.Api\IESEnterprise.Api.csproj" `
  --context SalesDbContext
```

If EF does not discover hand-added migrations, run the `Up()` SQL from the migration files directly, then insert history rows if you track them.

Verify:

```sql
SELECT OBJECT_ID(N'sales.ExchangeRates'), OBJECT_ID(N'sales.TenantReportingCurrencies');
SELECT migration_id FROM sales.__EFMigrationsHistory ORDER BY migration_id;
```
