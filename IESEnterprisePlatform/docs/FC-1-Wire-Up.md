# FC-1 remaining wire-up (local)

Domain + command + endpoint class are on `feature/fc-1-crm-event-enrichment`.
Apply these three local edits, then build.

## 1. Program.cs (one line)

After `app.MapCrmEndpoints();` add:

```csharp
app.MapCrmOpportunityValueEndpoints(); // FC-1
```

## 2. ApiClient.cs

After `AssignOpportunityAsync`:

```csharp
    // FC-1 — update estimated value / currency / expected close date (raises OpportunityValueChanged).
    public Task UpdateOpportunityValueAsync(
        Guid opportunityId, UpdateOpportunityValueRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/opportunities/{opportunityId}/value", request, ct);
```

Near other CRM request DTOs (after `AssignOpportunityRequest`):

```csharp
// FC-1 — opportunity value update (maps to UpdateOpportunityValueCommand)
public sealed record UpdateOpportunityValueRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    decimal? EstimatedValue = null,
    string? Currency = null,
    DateTimeOffset? ExpectedCloseDate = null);
```

Or copy the full patched file from project artifacts: `ApiClient.FC1.cs`.

## 3. OpportunityDetail.razor (Overview had no edit control)

**A.** Next to Estimated Value / Expected Close Date, add an Edit button (open dialog when not closed):

```razor
@if (!IsClosed(_opp.Status))
{
    <RadzenButton Text="Edit value" ButtonStyle="ButtonStyle.Light" Size="ButtonSize.Small"
                  Click="@(() => _showValueEdit = true)" />
}
```

**B.** Before closing `</div>` of the page shell (near other dialogs), embed:

```razor
<OpportunityValueEditDialog Visible="@_showValueEdit"
                            VisibleChanged="@(v => _showValueEdit = v)"
                            TenantId="@TenantId"
                            BusinessUnitId="@BusinessUnitId"
                            OpportunityId="@OpportunityId"
                            EstimatedValue="@_opp?.EstimatedValue"
                            Currency="@_opp?.Currency"
                            ExpectedCloseDate="@_opp?.ExpectedCloseDate"
                            OnSaved="@ReloadAsync" />
```

**C.** In `@code`:

```csharp
private bool _showValueEdit = false;
```

Reuse existing reload path after stage changes for `ReloadAsync` (or call the same method that loads `_opp`).

## Verify

1. Build solution.
2. PUT `/api/crm/opportunities/{id}/value` with body `{ tenantId, businessUnitId, estimatedValue, currency, expectedCloseDate }` → 204.
3. Confirm outbox / MassTransit carries `OpportunityValueChanged`.
4. Existing Sales consumers still compile (optional trailing event params).
