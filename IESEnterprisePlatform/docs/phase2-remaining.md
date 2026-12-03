# Phase 2 remaining work (status)

## P2-07 Bundle pricing
- **Repo:** `AddBundleToQuoteCommand.cs` has correct `Calculate(..., context, rules, fields)`.
- **Local:** Delete any *duplicate* `AddBundleToQuoteCommand` / handler from `SalesCommands.cs` (CS8646).
- Keep a single definition only.

## P2-11 Email suppression
**Done in code:** entity, EF config, `DbSet`, DI, worker skip-if-suppressed, unsubscribe endpoint.
**You still need (local):**
```bash
dotnet ef migrations add AddEmailSuppressions \
  --project src/Engagement/IESEnterprise.CampaignManagement \
  --startup-project src/Presentation/IESEnterprise.Api \
  --context MarketingDbContext
```
Then apply migrations for each tenant marketing DB.

Optional: `List-Unsubscribe` header on outbound mail (see `phase2-p2-11-suppression-wiring.md`).

## P2-09 Activity timestamps (AI-10)
Domain already has `DueAt`, `OccurredAt`, `CompletedAt`, `CreatedAt` on `Activity`.
No schema gap found. Remaining work is **tool/MCP contracts** ensuring AI-created tasks/calls pass `dueAt` / `occurredAt` when scheduling — track under activity create tools if any still omit them.

## P2-03 Runtime ID resolution
- **Partial (planner):** schema validation + no invented GUIDs in `GoalToWorkflowFeature`.
- **Executor:** `WorkflowStepIdResolver` + consumer seeds bag from succeeded steps and rewrites args before invoke (empty GUID props + `{{stepN.prop}}` / `{{prop}}`).
