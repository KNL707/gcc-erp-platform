# SLS-03 Apply Notes

**Branch:** `feature/sls-quote-to-cash`  
**Date:** 2026-12-16

## Delivered in code

1. `Money` — `ScaleFor`, constructor rounding (`AwayFromZero`), 3-dp BHD/KWD/OMR, 2-dp AED/SAR/QAR/USD/EUR.
2. `TaxSnapshot` + `VatCategory` + `TaxRoundingMethod` under SalesManagement ValueObjects.
3. `Account.TaxRegistrationNumber` + `SetTaxRegistrationNumber` (nullable, max 50).
4. `Quote.BaseCurrencyCode` / `ExchangeRate` + `SetCurrencyContext`.
5. `QuoteLine` tax columns + `ApplyTaxSnapshot` / computed `TaxSnapshot`.
6. Migrations:
   - `20261216180000_AddAccountTaxRegistrationNumber` (CRM)
   - `20261216180100_AddQuoteTaxSnapshotAndCurrency` (Sales)
7. Tests: `MoneyScaleTests` (BHD 10% → 1.000, AED 5% → 5.00).

## Local follow-up (required)

1. Confirm CRM schema name is `crm` (migration assumes it). Adjust if tenant DB uses `dbo`.
2. Map `TaxRegistrationNumber` in `AccountConfiguration` if not already applied:
   `builder.Property(a => a.TaxRegistrationNumber).HasMaxLength(50);`
3. Regenerate EF Designer/snapshots if your pipeline requires them:
   ```bash
   dotnet ef migrations add SyncSls03Snapshots --project ...CustomerRelationship
   # or remove hand migrations and re-add after model is complete
   ```
4. `QuoteCurrencyAndTaxConfiguration` may conflict with existing `OwnsMany(Lines)` — if model building fails, fold Tax* properties into `QuoteConfiguration`'s OwnsMany block and delete the additive class.
5. Run `dotnet test` for SharedKernel tests; full solution build including Web.
6. `graphify update .` after merge-ready.
