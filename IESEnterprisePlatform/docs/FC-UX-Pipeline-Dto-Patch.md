# Pipeline DTO patch (required for opportunity names)

In `Application/Queries/Salesqueries.cs` replace `PipelineEntryDto` with:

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

In `GetPipelineQueryHandler` SQL SELECT add:

```sql
OpportunityName,
AccountName,
ProbabilityPercent
```

And map them in the `new PipelineEntryDto(...)` call.

In Web `ApiClient.cs` mirror the same optional trailing fields on `PipelineEntryDto`.
