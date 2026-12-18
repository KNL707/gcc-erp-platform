# ADR-022: GCC Multi-Currency Precision Scale and Immutable Line-Level Tax Snapshots

- **Status:** Accepted
- **Date:** 2026-12-16
- **Session:** SLS-02 (Phase 0)
- **Bounded contexts:** `IESEnterprise.Platform.SharedKernel`, `IESEnterprise.SalesManagement`, `IESEnterprise.CustomerRelationship`

## Context

GCC currencies `BHD`, `KWD`, and `OMR` use **3** decimal places; `AED`, `SAR`, `QAR` (and common `USD`/`EUR`) use **2**. Existing money columns are often `decimal(18,2)`. UAE/KSA B2B invoices need buyer TRN; future ZATCA / TaxCompliance clearance needs immutable per-line VAT metadata without recompute from live config.

## Decision

1. Widen SQL monetary columns on `Quote`, `QuoteLine`, and (when introduced) `SalesOrder`, `SalesOrderLine`, `CommissionRecord`, `CommissionLine` to **`decimal(18,4)`** (non-destructive widening; no value backfill required).
2. Enforce per-currency minor-unit rounding in SharedKernel `Money`: **3** for BHD/KWD/OMR; **2** for AED/SAR/QAR/USD/EUR; `MidpointRounding.AwayFromZero` (Rule 5.49).
3. Add nullable `TaxRegistrationNumber` to CRM `Account` (Rule 5.24) and snapshot it onto `SalesOrder` at confirmation.
4. Persist owned **`TaxSnapshot`** (`Rate`, `Jurisdiction`, `VatCategory`, `IsTaxInclusive`, `RoundingMethod`, `TaxAmount`) and `ExchangeRate` / base currency on every `QuoteLine` / `SalesOrderLine` (Rule 5.50). Never recompute historical tax from live tables.

## Consequences

- Eliminates silent 2-decimal truncation for 3-decimal GCC amounts.
- Enables future clearance integrations without further schema churn for tax fields.
- Presentation and AI outputs must format using currency scale, not a global 2-decimal assumption.
