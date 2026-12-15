# Chat Confirm Action — rich Advance Stage preview

The dialog you saw (`Confirm Action` over Opportunities) is **AiActionConfirmDialog**, not the AI Workflow review page.

## 1. Dialog UI (pushed)

`Components/Pages/Ai/AiActionConfirmDialog.razor` — better layout, entity id, field grid.

## 2. Registry — replace `crm_advance_opportunity_stage` buildPendingAction

In `AiToolRegistry.cs`, replace the sparse Stage-only preview with:

```csharp
        buildPendingAction: async (a, ct) =>
        {
            var opportunityId = a.GetProperty("opportunityId").GetGuid();
            var newStage = a.GetProperty("newStage").GetString()!;

            IESEnterprise.McpServer.Services.OpportunitySummaryDto? current = null;
            try
            {
                var token = tokenAccessor.Token ?? string.Empty;
                var list = await _api.ListOpportunitiesAsync(token, Slug(), Tenant(), Bu(), ct);
                current = list?.FirstOrDefault(o => o.OpportunityId == opportunityId);
            }
            catch { /* preview still works with args-only fields */ }

            var diffs = new List<AiFieldDiff>
            {
                new("Title", null, current?.Title ?? "(unknown)"),
                new("Stage", current?.Status ?? "(current)", newStage),
            };
            if (current?.AccountId is Guid acc)
                diffs.Add(new AiFieldDiff("Account ID", null, acc.ToString()));
            if (current?.ContactId is Guid con)
                diffs.Add(new AiFieldDiff("Contact ID", null, con.ToString()));
            if (current?.EstimatedValue is decimal val)
                diffs.Add(new AiFieldDiff("Estimated value", null,
                    $"{current.Currency ?? "AED"} {val:N0}"));
            if (current?.ExpectedCloseDate is DateTimeOffset ecd)
                diffs.Add(new AiFieldDiff("Expected close", null, ecd.ToString("dd MMM yyyy")));
            diffs.Add(new AiFieldDiff("Opportunity ID", null, opportunityId.ToString()));

            var title = current?.Title;
            var fromStage = current?.Status ?? "current stage";
            var rationale = string.IsNullOrWhiteSpace(title)
                ? $"Advance opportunity to stage '{newStage}'. Stage-gate document requirements still apply."
                : $"Advance '{title}' from {fromStage} → {newStage}. Stage-gate document requirements still apply.";

            return new AiPendingAction(
                "crm_advance_opportunity_stage",
                [new AiEntityDiffGroup("Opportunity", opportunityId, IsNewEntity: false, diffs)],
                rationale);
        });
```

Full file also under project artifacts: `Sprint1/AiToolRegistry.RICH_ADVANCE.cs`

```powershell
git pull origin feature/ai-provenance-sprint1
# apply registry block above
dotnet build
# restart Web
```

After that, Confirm Action for advance should show **Title, current→new Stage, value, account/contact ids**, not only `Stage (current)→Qualification`.
