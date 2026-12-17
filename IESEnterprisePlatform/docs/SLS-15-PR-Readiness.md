# SLS-15 — PR readiness (Quote-to-Cash program)

**Branch:** `feature/sls-quote-to-cash`  
**Target:** `main`  
**Program:** SLS-01 → SLS-15 (Quote-to-Cash + agentic guardrails)

## Delivered on this branch

| Slice | Outcome |
|---|---|
| SLS-01–07 | Domain audit, ADRs, quote restore, issue/reject/expire, discount authority foundation |
| SLS-08a/b | Approve → Accept + draft SalesOrder; best-effort Opportunity Won |
| SLS-09 | Public access token + anonymous public quote API |
| SLS-10–11 | Numbering, tenant slug public routes, standalone SalesOrder, Orders UI |
| SLS-12 | Public buyer Blazor page + share link |
| SLS-13 | MCP tools: issue, public link, list/get/confirm order (**no approve/cancel**) |
| SLS-14 | Admin role alias tests; AiToolRegistry Q2C registrations; closeout checklist |
| SLS-15 | This PR readiness note |

## Guardrails verified by design

- **5.51** Public quote: token path, POST for mutations, tenant from slug/token.
- **5.52** Agent writes via API/MediatR; approve not exposed to agents; pending-action pattern for registry writes.
- **5.49 / 5.50** Currency scale & tax snapshot rules documented (ADR-022); enforcement is ongoing on new columns.
- **ApproverRoleResolver** maps IES / Tenant / Platform Admin → `EnterpriseAdministrator`.

## Pre-merge checklist

- [ ] `dotnet build` solution green (already reported)
- [ ] Unit tests: `ApproverRoleResolverTests` green
- [ ] Architecture: `WriteToolsMustHavePendingActionTests` green after registry paste
- [ ] E2E smoke (from SLS-14):
  - [ ] Approve Issued quote as IES Administrator
  - [ ] SalesOrder appears; Confirm from Orders UI
  - [ ] Public link Accept/Decline
  - [ ] Optional agent issue/confirm tools
- [ ] No duplicate `ApproverRoleResolver` under `Application/Commands`
- [ ] Migrations applied on demo DB (public token, any SLS-09/10 migrations)

## Explicitly deferred (next program)

| Item | ADR / rule |
|---|---|
| CommissionPlan aggregate + accrual on confirm + clawback on cancel | ADR-023 |
| Full `AgentReportPolicy` cost/margin redaction on all sales tool DTOs | Rule 5.53 |
| IdempotencyBehaviour opt-in on every agent write command | Rule 5.52(c) depth |

## Suggested PR title / body

**Title:** `feat(sales): Quote-to-Cash (SLS-01–15) — approve, public buyer, orders, agent tools`

**Body summary:**

> Implements Quote-to-Cash on SalesManagement: issue/approve/accept paths, public buyer token + Blazor page, SalesOrder create/confirm UI, and MCP/AI tools for issue/link/confirm (approve remains human-only). Admin roles resolve to EnterpriseAdministrator for discount authority. Commission accrual deferred per ADR-023.

## Merge notes

Prefer squash or a tidy merge commit. Watch for conflicts in:

- `SalesCommands.cs` / `SalesEndpoints.cs`
- `AiToolRegistry.cs`
- `PlatformDbContext` / Sales EF configurations & migrations
