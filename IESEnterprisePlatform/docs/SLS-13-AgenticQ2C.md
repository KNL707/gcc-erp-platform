# SLS-13 — Agentic Quote-to-Cash tools (Rule 5.52)

## Principles

- All writes go through existing API → MediatR commands (no direct repositories).
- **Never** expose `sales_approve_quote` — discount authority is human-only.
- Issue / public-link / confirm may be agent-assisted with UI confirmation where registered.

## MCP tools pushed

| Tool | Kind | Notes |
|---|---|---|
| `sales_issue_quote` | write | Draft → Issued |
| `sales_add_bundle_to_quote` | write | Bundle lines |
| `sales_issue_public_link` | write | Token minted once |
| `sales_list_orders` | read | BU list |
| `sales_get_order` | read | Detail + lines |
| `sales_confirm_order` | write | Draft → Confirmed |

HTTP helpers: `McpApiClient.SalesQ2C.cs`.

## Local — AiToolRegistry (large file)

Register under Sales section (mirror CRM pattern). Write tools need `buildPendingAction` **or** an entry in `WriteToolsMustHavePendingActionTests.AllowedWithoutPendingAction`.

Suggested minimal pending text:

- `sales_issue_quote` — "Issues this draft quote (does not approve discounts)."
- `sales_confirm_order` — "Confirms draft order {orderNumber}; may create commission."

Add **IES Administrator** (and Tenant Admin) to `SuperAdminRoleNames` if not already, so admin circuits see all tools.

## Explicit non-goals

- Agent cancel order
- Agent approve quote
- Cost/margin fields in agent outputs (Rule 5.53)
