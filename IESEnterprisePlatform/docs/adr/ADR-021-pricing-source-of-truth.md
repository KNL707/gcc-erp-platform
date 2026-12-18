# ADR-021: Consolidate CPQ Pricing on PriceBook and Deprecate PriceList

- **Status:** Accepted
- **Date:** 2026-12-16
- **Session:** SLS-02 (Phase 0)
- **Bounded context:** `IESEnterprise.SalesManagement` (Engagement)

## Context

SalesManagement historically carried two pricing models: `PriceList` (older Sprint 8 path) and `PriceBook` / `PriceBookEntry` / `PriceRule` / `DiscountSchedule` / `IPricingStrategy` (current CPQ path). Quotes already bind to `PriceBookId` on the aggregate. SLS-01 verified that `QuoteDetailDto` projects `PriceBookId` and `QuoteWorkspace.razor` loads products via `ListProductsForPriceBookAsync` when a book is set.

## Decision

1. Designate **`PriceBook`** (and related entry/rule/schedule types) as the **single active pricing source** for `Quote`, future `SalesOrder`, and `SimulateQuotePricingQuery`.
2. **Freeze `PriceList`**: read-only for historical data; no new quote, order, or AI tool dependencies.
3. Persist and project `PriceBookId` on `Quote` / `QuoteDetailDto` / `QuoteLineDto` as needed (already present on aggregate + detail DTO as of `46936c0`).
4. Query `PriceBook` + `PriceBookEntry` for list/detail paths that span owned collections via two-step variable-based `SqlQueryRaw` (Rules 5.35–5.37).

## Consequences

- One catalog truth for human UI and agent tools.
- Sprint 8 test tenants still on `PriceList` must migrate entries to a `PriceBook` before relying on new CPQ features.
- No parallel pricing policy VOs; margin floors (SLS-04) extend `ApproverRoleResolver` / `ProductCost` / `CostPlusStrategy` against PriceBook-derived prices.
