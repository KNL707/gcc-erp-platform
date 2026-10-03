# CAM-BUDGET-1 — CampaignAggregates restore required

**Status:** Action required before compile

During Phase 1 push, `CampaignAggregates.cs` was accidentally overwritten with a placeholder string in two commits. The good content exists at commit `5ce325db40e3777a6f36cffb5067315eeb77d23a` (pre-incident).

## Required fix (one command)

```bash
git checkout 5ce325db40e3777a6f36cffb5067315eeb77d23a -- \
  IESEnterprisePlatform/src/Engagement/IESEnterprise.CampaignManagement/Domain/Aggregates/CampaignAggregates.cs
```

Then mark the two campaign classes as `partial` so the new budget method files compile:

1. Change `public sealed class SingleSendCampaign` → `public sealed partial class SingleSendCampaign`
2. Change `public sealed class WorkflowCampaign` → `public sealed partial class WorkflowCampaign`

Commit those two word changes.

## Already on the branch (safe)

- `SingleSendCampaign.Budget.cs` / `WorkflowCampaign.Budget.cs` — SetBudget / ClearBudget
- `CampaignSpendItem` entity + domain events
- `ICampaignSpendItemRepository` + SQL implementation
- EF configuration + migration `20261003060000_AddCampaignSpendItems`
- `MarketingDbContext` DbSet + query filter
- DI registration

After restore, Phase 1 domain/persistence is complete; Phase 2 (commands/queries) can start.
