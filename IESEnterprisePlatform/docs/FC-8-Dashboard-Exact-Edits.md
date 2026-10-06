# Restore Dashboard.razor then apply FC-8 edits

## CRITICAL — branch temporarily broke Dashboard.razor

A bad push replaced the file with a placeholder. Restore from the last good commit, then apply the three edits below.

```powershell
cd "D:\Intelligent Design\IESEnterprisePlatform"

git fetch origin

# Restore full file from last good commit on this branch
git checkout 972d166467d8df728057e5e7e9490ef9bbe73d9d -- `
  "src/Presentation/IESEnterprise.Web/Components/Pages/Dashboard.razor"
```

If your local copy is still intact and good, **keep local** instead of checking out.

Then apply these three edits (or use the patch at the bottom).

---

## Edit 1 — Open Deals tile (markup)

Find:

```razor
                    <ChildContent>
                        <RadzenText TextStyle="TextStyle.H4" class="kpi-value-lg rz-mb-0">@_openDealCount</RadzenText>
                    </ChildContent>
                </RadzenTileLayoutItem>

                var tPipelineValue = Tile("sales.kpi.pipelineValue"
```

Replace with:

```razor
                    <ChildContent>
                        <RadzenStack Gap="0.25rem">
                            <RadzenText TextStyle="TextStyle.H4" class="kpi-value-lg rz-mb-0">@_openDealCount</RadzenText>
                            <DashboardPipelineSourceNote OpenDealCount="@_openDealCount"
                                                        ProjectionOpenCount="@_projectionOpenCount" />
                        </RadzenStack>
                    </ChildContent>
                </RadzenTileLayoutItem>

                var tPipelineValue = Tile("sales.kpi.pipelineValue"
```

---

## Edit 2 — field

Find:

```csharp
    private int          _openDealCount;
    private decimal      _openPipelineValue;
```

Replace with:

```csharp
    private int          _openDealCount;
    private int?         _projectionOpenCount;
    private decimal      _openPipelineValue;
```

---

## Edit 3 — after CRM open KPIs are computed

Find:

```csharp
            _openDealCount     = openOpps.Count;
            _openPipelineValue = openOpps.Sum(o => o.EstimatedValue ?? 0m);
            _wonValue          = opportunities
```

Replace with:

```csharp
            _openDealCount     = openOpps.Count;
            _openPipelineValue = openOpps.Sum(o => o.EstimatedValue ?? 0m);
            // FC-8: sales projection open count (labeled drift vs CRM)
            try
            {
                if (buId != Guid.Empty)
                {
                    var proj = await Api.GetPipelineAsync(tenantId, buId);
                    _projectionOpenCount = proj?.Count(p => p.IsOpen) ?? 0;
                }
                else
                {
                    _projectionOpenCount = null;
                }
            }
            catch
            {
                _projectionOpenCount = null;
            }
            _wonValue          = opportunities
```

---

## Commit restore + edits

```powershell
git add "src/Presentation/IESEnterprise.Web/Components/Pages/Dashboard.razor"
git commit -m "FC-8: Dashboard pipeline source note + projection open count"
git push origin feature/fc-6-forecast-aggregate
```

Component `DashboardPipelineSourceNote.razor` is already on the branch under Components/Pages/.
