# SLS-02 — QuoteWorkspace Product Picker Verification

**Date:** 2026-12-16  
**Branch:** `feature/sls-quote-to-cash` @ `46936c0`  
**Result:** No code change required for the v16 §6.2 empty-picker regression.

## Evidence

1. `Quote` aggregate exposes `PriceBookId` and `SetPriceBook`.
2. `QuoteDetailDto` includes `Guid? PriceBookId = null` (trailing optional).
3. `GetQuoteDetailQueryHandler` projects `quote.PriceBookId` into the DTO.
4. `QuoteWorkspace.razor` `LoadAsync`:
   - If `PriceBookId` is set → `Api.ListProductsForPriceBookAsync(pbId, TenantId)`.
   - Else → empty product list; Draft UI shows Price Book dropdown until set.
5. Add Line is disabled when `PriceBookId` is null.

## Residual risks (not SLS-02 blockers)

- Empty product list if the bound price book has zero active entries.
- ApiClient / DTO property-name drift (historical ProductId JSON issue was already fixed server-side).
- Tax KPI still shows "Pending" until SLS-03 TaxSnapshot work.

## Follow-up

SLS-05 will wire `SimulateQuotePricingQuery` into the workspace for live totals/VAT/margin indicators.
