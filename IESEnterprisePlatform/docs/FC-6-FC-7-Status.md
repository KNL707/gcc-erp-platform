# FC-6 / FC-7 status

## FC-6 completeness

| Item | Status |
|------|--------|
| Domain | Done |
| EF + commands | Done |
| Migration scaffold | Local — strip non-FC-6 tables then `database update` |
| RLS | SQL after tables |
| API write | `ForecastEndpoints.cs` |
| Permission seeds Forecast:Override | Still open |
| Full submit fidelity | Needs **FC-2** |

## FC-7 started (same branch)

| Query | Notes |
|-------|--------|
| GetForecastSummary | Groups by BU from submitted lines; Closed/Quota/Coverage partial |
| GetForecastDetail | Line-level |
| GetForecastHistory | Submissions for period |
| GetOpenPipelineForPeriod | Live open pipeline for draft UI |

## Program.cs

```csharp
app.MapForecastEndpoints();
```

## Apply migration reminder

Edit `*AddForecastSubmissions*` Up() to only ForecastPeriods / ForecastSubmissions / ForecastLines, then `dotnet ef database update`.
