# Required local paste (if build fails)

## 1. Make ApiClient partial

In `ApiClient.cs` change:
```csharp
public sealed class ApiClient
```
to:
```csharp
public sealed partial class ApiClient
```

Then `ApiClient.SalesForecastExtras.cs` compiles.

## 2. PipelineEntryDto — replace existing record with:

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

Mirror the same SELECT columns in `Salesqueries.cs` GetPipeline handler.

## 3. Program.cs (API)

After MapSalesEndpoints:
```csharp
app.MapSalesCurrencyEndpoints();
app.MapSalesStageProbabilityEndpoints();
app.MapSalesTerritoryQuotaEndpoints();
app.MapForecastEndpoints();
```

## 4. Migration

```powershell
dotnet ef database update `
  --project "src\Engagement\IESEnterprise.SalesManagement\IESEnterprise.SalesManagement.csproj" `
  --startup-project "src\Presentation\IESEnterprise.Api\IESEnterprise.Api.csproj" `
  --context SalesDbContext
```
Or run `Manual_AddPipelineForecastColumns.sql`.
