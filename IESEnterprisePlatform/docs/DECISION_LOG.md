# Decision Log — IES Enterprise Platform (ClarionSphere)

Append-only record of architecture and product decisions. Detailed ADRs live under `docs/adr/`.

| ID | Date | Decision | Status | Summary |
|---|---|---|---|---|
| **ADR-021** | 2026-12-16 | CPQ Pricing Source of Truth | Accepted | Consolidate quote/order/AI pricing on `PriceBook`; freeze `PriceList`; `PriceBookId` on Quote/DTOs (verified on main). |
| **ADR-022** | 2026-12-16 | GCC Currency Scale & Tax Snapshots | Accepted | SQL money `decimal(18,4)`; Money VO 3-dp for BHD/KWD/OMR; Account TRN; line-level `TaxSnapshot`. |
| **ADR-023** | 2026-12-16 | SalesOrder & Commission Placement | Accepted | Keep `SalesOrder` and `CommissionRecord` in SalesManagement; commissions on confirm; clawback lines on cancel. |
| **ADR-024** | 2026-12-16 | Public Quote Link & Agent Guardrails | Accepted | SHA256 single-use POST-only public tokens; stage-gate PDF before Won; IdempotencyBehaviour; autonomy allowlist + cost redaction. SLS-01: `Quote.Approve` currently = Accept. |

## SLS-01 verification notes (2026-12-16)

- Branch: `feature/sls-quote-to-cash` @ `46936c0` (= main at branch creation).
- Paths: code lives under `src/Engagement/...` and `src/Presentation/...` (not legacy plan paths).
- QuoteWorkspace product picker: **not** the v16 empty-picker regression; products load from bound `PriceBookId`.
- Stage gate: ClosedWon requires attachment Stage tag `Negotiation`.

## SLS-15 program completion (2026-12-18)

- Branch tip includes SLS-08 → SLS-14: Approve→SalesOrder, public buyer API/page, Orders UI, MCP Q2C tools, admin approver aliases, AiToolRegistry Q2C registrations.
- **In scope complete** for operator Quote-to-Cash and agent assist (issue/link/confirm only).
- **Deferred:** CommissionPlan accrual/clawback (ADR-023 implementation), full Rule 5.53 redaction audit, deep IdempotencyBehaviour coverage on every agent write.
- PR readiness: `docs/SLS-15-PR-Readiness.md`.
