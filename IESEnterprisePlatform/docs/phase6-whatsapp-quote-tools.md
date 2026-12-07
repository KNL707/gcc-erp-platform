# P6 — WhatsApp summarizer + Quote issue/bundle

## New tools

| Tool | Write? | Notes |
|------|--------|-------|
| `whatsapp_list_unmatched_inbound` | No | P1-10 wraps body; suggest from metadata only; no send |
| `sales_issue_quote` | Yes | Draft → Issued only; no approve |
| `sales_add_bundle_to_quote` | Yes | P2-07 bundle add; no approve |

## Wire registry + executor

See snippets in repo doc and Grok artifacts `phase6-whatsapp-quote-tools.md`.

## P1-08

Approve endpoint already uses JWT `ApproverRoleResolver` (fail closed). Agents must not call approve.
