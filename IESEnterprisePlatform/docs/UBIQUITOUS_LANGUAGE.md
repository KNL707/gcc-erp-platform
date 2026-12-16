# Ubiquitous Language — Sales Management & Quote-to-Cash

Terms introduced or clarified by the Sales Management Master Plan (SLS-02 / ADRs 021–024). Align code names with these definitions.

## Sales Order (`SalesOrder`)

An immutable commercial commitment created inside **SalesManagement** upon quote acceptance, carrying snapshotted line prices, FX rate, `TaxSnapshot`s, and buyer TRN. Lifecycle: Draft → Confirmed → Fulfilled | Cancelled.

## Tax Snapshot (`TaxSnapshot`)

Owned value object persisted per `QuoteLine` and `SalesOrderLine` capturing VAT rate, jurisdiction, category, tax-inclusive flag, rounding method, and tax amount **at transaction time**. Historical tax is never recomputed from live configuration.

## Commission Plan (`CommissionPlan`)

Versioned, effective-dated compensation schedule in SalesManagement defining quota/attainment tiers and commission percentages for sales representatives.

## Commission Record (`CommissionRecord`)

Auditable compensation ledger aggregate generated on `SalesOrderConfirmed`, containing positive earning `CommissionLine`s and negative clawback `CommissionLine`s on cancellation (historical lines are never mutated).

## Quote Acceptance Token (`QuoteAcceptanceToken`)

Single-use, SHA256-hashed opaque credential scoped to one `TenantId` and `QuoteId`, enabling unauthenticated buyer review (`GET`) and explicit acceptance (`POST`) with expiry on `Quote.ValidUntil`.

## Quote Revision (`QuoteRevision`)

Numbered iteration (`RevisionLabel` / `NumberBase`) of a `Quote` when a buyer or approver rejects an issued quote with a structured rejection reason (revision lineage already partially exists on `Quote.CloneFrom`).

## Price Book (`PriceBook`)

Canonical CPQ pricing catalog (entries, rules, discount schedules). Sole active source for quote/order pricing and simulation; supersedes `PriceList` for new work.

## Quote acceptance (current code vs target language)

- **Today (SLS-01):** domain method `Approve` sets status **Accepted** and raises `QuoteAccepted`.
- **Target language:** **Accept** = commercial acceptance of an Issued quote (customer or internal closer). Internal multi-step approval, if introduced later, is a separate concept (`PendingApproval`) and must not overload Accept.
