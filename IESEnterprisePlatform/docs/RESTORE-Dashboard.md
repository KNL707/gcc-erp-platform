# Dashboard.razor is a PLACEHOLDER on this branch — restore it

```powershell
cd "D:\Intelligent Design\IESEnterprisePlatform"

git fetch origin main

# Path A — solution is repo root:
git checkout origin/main -- "src/Presentation/IESEnterprise.Web/Components/Pages/Dashboard.razor"

# Path B — monorepo with IESEnterprisePlatform/ prefix:
# git checkout origin/main -- "IESEnterprisePlatform/src/Presentation/IESEnterprise.Web/Components/Pages/Dashboard.razor"
```

## Keep Shared note (already on branch)

`Components/Shared/DashboardPipelineSourceNote.razor` is complete.
Delete the empty Pages copy if present:

```powershell
Remove-Item -ErrorAction SilentlyContinue `
  "src\Presentation\IESEnterprise.Web\Components\Pages\DashboardPipelineSourceNote.razor"
```

## Optional FC-8 embed (after restore from main)

Under Open Deals KPI `ChildContent`:

```razor
<RadzenStack Gap="0.25rem">
    <RadzenText TextStyle="TextStyle.H4" class="kpi-value-lg rz-mb-0">@_openDealCount</RadzenText>
    <DashboardPipelineSourceNote OpenDealCount="@_openDealCount"
                                ProjectionOpenCount="@_projectionOpenCount" />
</RadzenStack>
```

Field:
```csharp
private int? _projectionOpenCount;
```

After setting `_openDealCount` from CRM open opps, load projection count via `Api.GetPipelineAsync`.

Then:
```powershell
git add src/Presentation/IESEnterprise.Web/Components/Pages/Dashboard.razor
git commit -m "Restore Dashboard.razor from main + FC-8 source note"
git push origin feature/fc-6-forecast-aggregate
```
