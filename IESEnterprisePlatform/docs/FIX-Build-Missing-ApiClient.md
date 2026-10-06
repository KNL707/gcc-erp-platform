# Clear remaining Web build errors

```powershell
git pull origin feature/fc-6-forecast-aggregate
```

## Required: ApiClient must be partial

`ApiClient.cs`:
```csharp
public sealed partial class ApiClient
```

## If CS0101 duplicate PipelineEntryDto

You already have an old `PipelineEntryDto` in `ApiClient.cs`. **Delete the old one** and keep the extended record in `ApiClient.SalesMissing.cs` (has OpportunityName/AccountName/ProbabilityPercent).

Or replace the old record in place with the extended one and remove the duplicate from SalesMissing.

## StageProbabilities.razor

```razor
Disabled="@(_loading || _saving)"
```

## Rebuild
