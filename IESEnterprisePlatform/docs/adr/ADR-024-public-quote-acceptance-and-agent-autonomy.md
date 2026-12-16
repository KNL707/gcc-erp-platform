# ADR-024: Tokenized Public Quote Acceptance and Agent-Safe Sales Guardrails

- **Status:** Accepted
- **Date:** 2026-12-16
- **Session:** SLS-02 (Phase 0)
- **Bounded contexts:** SalesManagement, CustomerRelationship, CampaignManagement, Platform.AiFramework, McpServer, Api host

## Context

Unauthenticated buyer acceptance links and MCP/AI write tools introduce prefetch auto-accept, replay, cross-tenant leakage, prompt-injected discounts, and cost/margin leakage risks.

### SLS-01 baseline (branch `feature/sls-quote-to-cash` @ `46936c0`)

- `QuoteStatus`: Draft, Issued, Accepted, Rejected, Expired only — **no PendingApproval**.
- Domain method **`Quote.Approve(...)` currently transitions Issued → Accepted** and raises **`QuoteAccepted`**. There is **no** separate `Accept` method.
- UI “Submit for Approval” issues the quote; UI “Approve” calls the approve path that accepts.
- `MarkOpportunityWonHandler` enforces `StageDocumentRequirements`: ClosedWon requires a document tagged **`Negotiation`**.
- `EmailSuppression` is a flat reason string (P2-11); transactional vs marketing category policy is still future work (SLS-07).

## Decision

### A. Public acceptance link

1. Single-use, SHA256-hashed opaque tokens (`QuoteAcceptanceToken`) scoped to TenantId + QuoteId, expiring on `Quote.ValidUntil`.
2. Add `/public/quotes` to `TenantResolutionMiddleware.ExcludedPathPrefixes`; manually resolve `ITenantContext` before any DbContext use (Rule 5.51).
3. `GET /public/quotes/{token}` is **read-only** (prefetch-safe).
4. `POST .../accept` is rate-limited, requires explicit JSON confirmation (`AccepterName`, `Confirmed = true`), stamps `ChangeOrigin.CustomerExternal` + IP, consumes token, then runs the acceptance command path.
5. Expired or consumed tokens return **410 Gone** without leaking tenant data.

### B. Domain acceptance vs approval (binding for SLS-04 / SLS-08)

**Phase 1 (default):** Keep a single commercial acceptance transition Issued → Accepted.

- Introduce a clearly named domain API **`Quote.Accept(...)`** (customer/legal accept) that sets Accepted and raises `QuoteAccepted`.
- Retire or narrow the misnamed `Approve` path so “approve” is not overloaded with “accept”.
- Multi-step internal approval (`PendingApproval` status) is **deferred** unless Product explicitly prioritizes it; margin floors in SLS-04 may force a hold **without** inventing a second status until that decision is revisited.

### C. Stage-gate compliance

On `QuoteAccepted`, CRM consumer attaches the rendered Quote PDF as `OpportunityStageAttachment` with the tag required for ClosedWon (**`Negotiation`** per current `StageDocumentRequirements`) **before** invoking `MarkOpportunityWonHandler`.

### D. Transactional email

Resolve `IEmailDispatcher` in composition root; use `EmailCategory.Transactional` so quote issue/accept mail bypasses marketing unsubscribes while still blocking hard bounces and spam complaints (SLS-07).

### E. Agentic guardrails (Rule 5.52 / 5.53)

1. `SimulateQuotePricingQuery` accepts only IDs, quantities, and discount **percents** — never monetary amounts.
2. Margin/discount floors enforced in domain / `ApproverRoleResolver`.
3. Opt-in MediatR `IdempotencyBehaviour` for agent/network retries (SLS-06).
4. Write tools governed by `AiAutonomyActions` + `IAiWriteConfirmationService`.
5. Redact `UnitCost` / `MarginPercent` on agent outputs per `AgentReportPolicy` when caller lacks margin permission or channel is external.

## Consequences

- Legally defensible external acceptance audit trail.
- Deterministic AI safety without parallel policy frameworks.
- SLS-08 must reconcile command naming (`AcceptQuoteCommand`) with the SLS-01 Approve/Accept reality before consumers land.
