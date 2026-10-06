# FC-8 — Dashboard source label (local edit)

Dashboard.razor is large; apply this under the Sales KPI tiles (after Open Deals / Pipeline Value row).

## Markup (after the first sales KPI row of tiles)

```razor
@* FC-8: do not show two unlabeled pipeline numbers *@
<RadzenText TextStyle="TextStyle.Caption" class="rz-text-secondary-color rz-mb-0">
    Source: CRM opportunities (authoritative).
    Forecast and Sales Pipeline use the sales projection —
    <RadzenLink Path="/sales/pipeline" Text="pipeline" /> ·
    <RadzenLink Path="/sales/forecast" Text="forecast" />.
    @if (_projectionOpenCount is not null && _projectionOpenCount != _openDealCount)
    {
        <span>
            Projection open: @_projectionOpenCount
            (differs from CRM open deals — reconcile / FC-2).
        </span>
    }
</RadzenText>
```

## Code fields + load (in LoadDashboardDataAsync after opportunities)

```csharp
private int? _projectionOpenCount;
private decimal? _projectionOpenValue;

// after CRM KPIs loaded:
try
{
    if (ActiveBusinessUnitId != Guid.Empty)
    {
        var proj = await Api.GetPipelineAsync(UserContext.TenantId.Value, ActiveBusinessUnitId);
        _projectionOpenCount = proj?.Count(p => p.IsOpen) ?? 0;
        _projectionOpenValue = proj?.Where(p => p.IsOpen).Sum(p => p.EstimatedValue ?? 0m) ?? 0m;
    }
}
catch
{
    _projectionOpenCount = null;
    _projectionOpenValue = null;
}
```

## MainLayout nav (if not applied)

```razor
<RadzenPanelMenuItem Text="Forecast" Icon="analytics" Path="/sales/forecast" />
<RadzenPanelMenuItem Text="Team Forecast" Icon="groups" Path="/sales/forecast/team" />
<RadzenPanelMenuItem Text="Quotas" Icon="flag" Path="/sales/quotas" />
```
