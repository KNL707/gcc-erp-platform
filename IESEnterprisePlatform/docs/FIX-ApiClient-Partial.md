# Fix CS0260 + missing forecast types

## 1. Make ApiClient partial (required)

In `ApiClient.cs` line ~23, change:

```csharp
public sealed class ApiClient
```

to:

```csharp
public sealed partial class ApiClient
```

This unlocks:
- `ApiClient.Forecast.cs`
- `ApiClient.SalesForecastExtras.cs` (currency)

## 2. Pull

```powershell
git pull origin feature/fc-6-forecast-aggregate
```

## 3. StageProbabilities Disabled (RZ9986)

Change:
```razor
Disabled="_loading||_saving"
```
to:
```razor
Disabled="@(_loading || _saving)"
```

## 4. EnsureForecastPeriod JSON shape

API returns `{ "periodId": "..." }`. Client uses `EnsureForecastPeriodResult(Guid PeriodId)` with case-insensitive JSON — OK.

If PeriodId stays empty, change result to match camelCase via:
```csharp
public sealed record EnsureForecastPeriodResult(
    [property: System.Text.Json.Serialization.JsonPropertyName("periodId")] Guid PeriodId);
```
