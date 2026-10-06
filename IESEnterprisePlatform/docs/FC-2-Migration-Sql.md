# FC-2 — AddPipelineForecastColumns

```sql
ALTER TABLE sales.SalesPipelineEntries ADD Currency nvarchar(3) NULL;
ALTER TABLE sales.SalesPipelineEntries ADD ExpectedCloseDate datetimeoffset NULL;
ALTER TABLE sales.SalesPipelineEntries ADD OwnerUserId uniqueidentifier NULL;
ALTER TABLE sales.SalesPipelineEntries ADD OwnerName nvarchar(200) NULL;
ALTER TABLE sales.SalesPipelineEntries ADD ClosedAt datetimeoffset NULL;
ALTER TABLE sales.SalesPipelineEntries ADD ValueAtClose decimal(18,2) NULL;
ALTER TABLE sales.SalesPipelineEntries ADD CurrencyAtClose nvarchar(3) NULL;
```

Or scaffold:

```powershell
dotnet ef migrations add AddPipelineForecastColumns `
  --project "src\Engagement\IESEnterprise.SalesManagement\IESEnterprise.SalesManagement.csproj" `
  --startup-project "src\Presentation\IESEnterprise.Api\IESEnterprise.Api.csproj" `
  --context SalesDbContext `
  --output-dir "Infrastructure\Persistence\Migrations"
```

Then strip any non-FC-2 noise from Up() and `database update`.

## Domain merge

`SalesPipelineEntry.FC2.cs` is written as `partial class`. Either:

1. Add `partial` to the existing `SalesPipelineEntry` class declaration, **or**
2. Copy the FC-2 properties/methods into the main file and delete the partial.

Existing `MarkWon`/`MarkLost` should call `StampClosedWon`/`StampClosedLost` when close facts are known.

## CRM query

Implement `SystemListOpportunitiesForReconcileQuery` handler in CRM (primitives only).

## Admin endpoint (optional)

`POST /api/sales/pipeline/reconcile` → `ReconcilePipelineProjectionCommand`.
