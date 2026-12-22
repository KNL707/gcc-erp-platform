# CM-0 — Customer Master decisions gate (Wave A)

**Date:** 2026-12-22  
**Branch:** `feature/sls-15b-customer-master`  
**Source plan:** `IES_Customer_Master_Nine_Domain_Plan_v1.md`  
**Status:** Closed with recommendations adopted

## D-1 … D-10 (accepted)

| # | Decision | Resolution |
|---|----------|------------|
| **D-1** | Backfill promotion | Auto-promote only accounts with **confirmed orders**; others on demand at next order/quote with Customer required |
| **D-2** | Customer ownership | Keep **Sales** `Customer` (locked). Revisit only if AR needs it before Sales |
| **D-3** | Shared VOs | **Move** `PostalAddress` (+ later Email/Phone/TRN) into SharedKernel in CM-1. Email/Phone remain in CRM this wave; type-align in CM-2 without dual definitions long-term |
| **D-4** | Banking & collections | **Defer** entirely to AR Phase 2 — no IBAN/bank capture in Phase 1 |
| **D-5** | Credit exposure pre-AR | Confirmed-not-invoiced SalesOrders only; UI must state blind spot |
| **D-6** | Field-level audit | Yes for credit / terms / tax / owner / blocks only |
| **D-7** | Effective dating | Only: credit limit, payment terms, tax regs/exemptions, relationships, default price book, owner |
| **D-8** | Tenant defaults | `SalesTenantSettings` in Sales (CM-12 admin UI); seeded defaults in CM-1 for lookups/terms |
| **D-9** | Vendor role | `AccountRoles` on Account (CM-2); vendor master waits for Procurement |
| **D-10** | Lookup whitelist | Credit class, risk, channel, tier only via `SalesLookup` |

## ADR numbers

Repo `DECISION_LOG` ends at **ADR-024**. Plan ADRs map as:

| Plan name | Assigned ID | Title |
|-----------|-------------|--------|
| ADR-025 (profile model) | **ADR-025** | Customer Master profile model (Party / Customer Account / Site) |
| ADR-026 (system of record) | **ADR-026** | Attribute system of record after promotion |
| ADR-027 (credit semantics) | **ADR-027** | Credit hold / exposure / SoD on limit raise |

## Glossary (Wave A)

| Term | Definition |
|------|------------|
| **Party** | CRM `Account` — who they are |
| **Customer Account** | Sales `Customer` — how we trade |
| **Site** | `CustomerAddress` / future `CustomerSite` — bill-to / ship-to / registered |
| **Credit family** | Customer + PaysFor relationships for exposure rollup |
| **Exposure** | Confirmed not-yet-invoiced order totals (+ AR later) |
| **Consent** | CRM system of record; Customer reads, never copies |
| **Survivor / Loser** | Merge terminology (CM-11) |

## Repo baseline (`feature/sls-15b-customer-master`)

| Area | Status |
|------|--------|
| Sales `Customer` | Present: number, legal/trading, status, SourceCrmAccountId, contacts, addresses, credit limit, string terms, TRN, currency, parent, commercial blocks, merge |
| CRM `Account` | Present: name, type, industry, website, phone/email VOs, billing city/country, TRN, ParentAccountId, merge |
| `DocumentType.Customer` | Present (enum value 4); `SalesContract` = 5 |
| `EmailAddress` / `PhoneNumber` | CRM `CrmValueObjects` only |
| `PaymentTerm` aggregate | Added in CM-1 |
| `SalesLookup` | Added in CM-1 |
| Structured `PostalAddress` | SharedKernel CM-1 |
| CreditHold separate from OrderBlock | Order/Delivery/Billing exist; **CreditHold** still CM-5 |

*End CM-0.*
