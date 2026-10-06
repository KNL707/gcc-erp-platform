# Next: Pipeline DTO + SQL (names on UI)

## ApiClient.cs (Web)

```csharp
public sealed record PipelineEntryDto(
    Guid Id,
    Guid OpportunityId,
    string Stage,
    decimal? EstimatedValue,
    decimal? WeightedValue,
    bool IsOpen,
    bool IsWon,
    bool IsLost,
    int? ReadinessScore = null,
    string? PurchaseLikelihood = null,
    string? OpportunityName = null,
    string? AccountName = null,
    decimal? ProbabilityPercent = null);
```

## Salesqueries.cs — same DTO + GetPipelineQueryHandler SELECT

Add to SELECT list: `OpportunityName`, `AccountName`, `ProbabilityPercent`
Add to `PipelineRawRow` and `new PipelineEntryDto(...)`.

## EF config (optional if convention maps)

In `SalesPipelineEntryConfiguration` after PurchaseLikelihood:

```csharp
builder.Property(x => x.Currency).HasMaxLength(3);
builder.Property(x => x.ExpectedCloseDate);
builder.Property(x => x.OwnerUserId);
builder.Property(x => x.OwnerName).HasMaxLength(200);
builder.Property(x => x.ClosedAt);
builder.Property(x => x.ValueAtClose).HasPrecision(18, 2);
builder.Property(x => x.CurrencyAtClose).HasMaxLength(3);
```

## Migration

```powershell
dotnet ef migrations add AddPipelineForecastColumns `
  --project "src\Engagement\IESEnterprise.SalesManagement\IESEnterprise.SalesManagement.csproj" `
  --startup-project "src\Presentation\IESEnterprise.Api\IESEnterprise.Api.csproj" `
  --context SalesDbContext `
  --output-dir "Infrastructure\Persistence\Migrations"

dotnet ef database update `
  --project "src\Engagement\IESEnterprise.SalesManagement\IESEnterprise.SalesManagement.csproj" `
  --startup-project "src\Presentation\IESEnterprise.Api\IESEnterprise.Api.csproj" `
  --context SalesDbContext
```

Or run `Manual_AddPipelineForecastColumns.sql` then insert a row into `__EFMigrationsHistory` only if you track EF history for hand SQL.

## Delete obsolete file

If present, delete `SalesPipelineEntry.FC2.cs` (fields are now in main `SalesPipelineEntry.cs`).
