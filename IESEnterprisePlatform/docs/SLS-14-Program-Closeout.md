# SLS-14 — Quote-to-Cash program closeout

## Status snapshot (branch `feature/sls-quote-to-cash`)

| Area | Status |
|---|---|
| Quote lifecycle (Draft → Issued → Accepted/Rejected/Expired) | Done |
| Approve + discount authority + admin aliases | Done (`Application/Services/ApproverRoleResolver.cs`) |
| Public buyer token + API + Blazor page | Done (SLS-09 / SLS-12) |
| SalesOrder from accept + standalone order | Done (SLS-08 / SLS-11) |
| Order list/workspace Confirm/Cancel UI | Done |
| MCP agent tools (issue/link/orders, **no approve**) | Done (SLS-13) |
| Web `AiToolRegistry` registration for new tools | **Local paste** (large file) |
| Commission aggregate / UI | Out of scope this program (enum only in value objects) |

## E2E smoke (operator)

1. **Create** quote → add priced lines → **Issue**.
2. **Approve** as IES Administrator (must not show empty approver role).
3. Confirm **SalesOrder** created (SO- prefix) and appears under **Orders**.
4. **Confirm** order from Order workspace.
5. **Share public link** → open `/public/quote/{slug}/{token}` anonymously → Accept/Decline.
6. Optional: agent `sales_issue_quote` / `sales_confirm_order` after registry paste.

## Local residual — AiToolRegistry

See `docs/SLS-14-AiToolRegistry-Snippet.md`. Paste into `Build()` near other `sales_*` tools. Write tools need `buildPendingAction` **or** an allow-list entry in `WriteToolsMustHavePendingActionTests`.

Also add to `SuperAdminRoleNames` if missing:

```csharp
"IES Administrator",
"Tenant Administrator",
```

## SLS-15 (optional follow-up)

- Commission plan + accrual on `SalesOrderConfirmed`
- Agent cost/margin redaction audit (Rule 5.53)
- PR into `main` after E2E green
