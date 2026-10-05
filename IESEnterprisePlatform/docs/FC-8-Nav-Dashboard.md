# FC-8 — Nav links + Dashboard KPI source label

## 1. MainLayout.razor (Sales section)

Find:

```razor
<RadzenPanelMenuItem Text="Forecast" Icon="analytics" Path="/sales/forecast" />
```

Replace with:

```razor
<RadzenPanelMenuItem Text="Forecast" Icon="analytics" Path="/sales/forecast" />
<RadzenPanelMenuItem Text="Team Forecast" Icon="groups" Path="/sales/forecast/team" />
<RadzenPanelMenuItem Text="Quotas" Icon="flag" Path="/sales/quotas" />
```

Optional under Enterprise/Settings (admin):

```razor
<RadzenPanelMenuItem Text="Stage probabilities" Icon="percent" Path="/settings/stage-probabilities" />
```

## 2. Dashboard KPI unification (F17)

Today Dashboard **Open Deals / Pipeline Value** come from **CRM Opportunity** (authoritative), while `/sales/forecast` uses **SalesPipelineEntry** projection via `GetOpenPipelineForPeriod`.

Until FC-2 reconcile drift is measured near zero, **do not silently switch** the Dashboard to the projection.

### Required UX (plan)

Under the Sales KPI tiles (Open Deals / Pipeline Value), add a caption:

```razor
<RadzenText TextStyle="TextStyle.Caption" class="rz-text-secondary-color rz-mb-0">
    Source: CRM opportunities (authoritative).
    Forecast page uses sales pipeline projection —
    <RadzenLink Path="/sales/forecast" Text="open forecast" />.
</RadzenText>
```

Optional secondary line after loading projection count (same BU):

```csharp
// In LoadDashboardDataAsync after opportunities load:
try
{
    var proj = await Api.GetOpenPipelineForPeriodAsync(tenantId, buId);
    _projectionOpenCount = proj?.Count ?? 0;
    _projectionOpenValue = proj?.Sum(p => p.EstimatedValue ?? 0m) ?? 0m;
}
catch { /* non-fatal */ }
```

```razor
@if (_projectionOpenCount != _openDealCount)
{
    <RadzenText TextStyle="TextStyle.Caption" class="rz-text-secondary-color">
        Projection: @_projectionOpenCount open / @FormatAed(_projectionOpenValue)
        (differs from CRM — check pipeline reconcile / FC-2).
    </RadzenText>
}
```

## 3. Territory / Rep grouping

Blocked on FC-2 (`OwnerUserId`, account→territory at snapshot). Team view remains **BusinessUnit** grouping until then.
