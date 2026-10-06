# Paste: PipelineEntryDto (ApiClient + Salesqueries)

## 1) Web — `ApiClient.cs`

Find `PipelineEntryDto` and replace with:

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

## 2) API — `Salesqueries.cs`

Same DTO shape as above.

In `GetPipelineQueryHandler` SQL, extend SELECT:

```sql
SELECT
    Id,
    OpportunityId,
    CurrentStage AS Stage,
    EstimatedValue,
    CAST(EstimatedValue * ProbabilityPercent / 100.0 AS decimal(18,4)) AS WeightedValue,
    CAST(CASE WHEN IsWon = 0 AND IsLost = 0 THEN 1 ELSE 0 END AS bit) AS IsOpen,
    IsWon,
    IsLost,
    ReadinessScore,
    PurchaseLikelihood,
    OpportunityName,
    AccountName,
    ProbabilityPercent
FROM [sales].[SalesPipelineEntries]
WHERE TenantId = {tenantId}
  AND BusinessUnitId = {businessUnitId}
  AND IsWon = 0 AND IsLost = 0
ORDER BY CurrentStage, EstimatedValue DESC
```

Update `PipelineRawRow` + `new PipelineEntryDto(...)` to include the three new properties.

## 3) SalesTerritoryDto on Web

If your Web DTO uses `Id` (not `TerritoryId`), quotas ValueProperty must be `Id`.
