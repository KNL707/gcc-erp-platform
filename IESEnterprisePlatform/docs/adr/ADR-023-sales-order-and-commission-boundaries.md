# ADR-023: Keep SalesOrder and CommissionRecord Inside SalesManagement

- **Status:** Accepted
- **Date:** 2026-12-16
- **Session:** SLS-02 (Phase 0)
- **Bounded context:** `IESEnterprise.SalesManagement` (Engagement)

## Context

Accounts Receivable (`FinancialLedger`) remains a stub (`SubledgerNotYetAvailableDomainException`). Quote, PriceBook, and SalesTerritory already live in SalesManagement. Splitting Order/Commission into new bounded contexts now would add R.7 registration cost and duplicate pricing/tax snapshot logic.

## Decision

1. Model **`SalesOrder` / `SalesOrderLine`**, **`CommissionPlan`**, and **`CommissionRecord` / `CommissionLine`** inside **`IESEnterprise.SalesManagement`**.
2. Extend `DocumentType` / `DocumentNumberingConfig` in EnterpriseStructure for server-side `SalesOrder` numbering.
3. Publish `QuoteAccepted`, `SalesOrderConfirmed`, and `SalesOrderCancelled` via `IOutboxDispatcher` **after** `SaveChangesAsync` (ADR-004 / Rule 5.8).
4. Calculate commissions on **`SalesOrderConfirmed`** (snapshot plan version); on **`SalesOrderCancelled`** append **negative clawback** `CommissionLine`s — never mutate historical earning lines.
5. Apply SESSION_CONTEXT RLS on parent tables and **join-based RLS** on line tables (Rule R.3); use two-step `SqlQueryRaw` for all order/commission list/detail queries.

## Consequences

- Accelerates Quote-to-Cash without blocking on AR.
- Clean Outbox seams allow payment-triggered commission triggers later without rewriting `CommissionRecord`.
- Pool-tier RLS tests must be extended when tables land (SLS-10 / SLS-12).
