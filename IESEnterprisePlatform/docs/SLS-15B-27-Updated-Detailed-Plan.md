# IES Enterprise Platform (ClarionSphere) — Updated Detailed Plan
## Sales Customer Master & Sales Expansion (SLS-15B + Phases 8–12 / SLS-16–SLS-27)

| | |
|--|--|
| **Version** | v2.2 (Updated detailed plan) |
| **Date** | 2026-12-19 |
| **Baseline** | SLS-01–SLS-15 complete (Quote-to-Cash, GCC scale/tax, public accept, SalesOrder, commission, MCP guardrails) |
| **Sources** | Master plan v2.1 + codebase reconciliation (paths, existing merge/scoring/Activity, Track 8 forecast, outbox reality) |
| **Primary path** | `src/Engagement/IESEnterprise.SalesManagement/` (single project; Domain / Application / Infrastructure folders — rule 5.14) |
| **Permissions** | `Resource:Action` (e.g. `Customer:Read`, not `Sales.Customers.Read`) |
| **Enums** | Explicit `ValueConverter<TEnum, string>` only |

**Companion docs**
- Session-level build checklists: `docs/SLS-15B-27-Session-Build-Specs.md`
- Dependency / decisions summary: `docs/SLS-15B-27-Reconciled-Phase-Plan.md`

---

## 1. Purpose (why this work exists)

### 1.1 Problem after SLS-15
Quote-to-cash works, but commercial identity still hangs off **CRM Account**. Sales cannot be sold or run cleanly **without CRM**, and CRM prospecting must not be forced to carry full ERP customer (credit, blocks, payment terms) too early.

### 1.2 Architectural goal (ADR-029)
1. **Sales owns `Customer` master** (`Customer`, `CustomerContact`, `CustomerAddress`) inside `SalesManagement`.
2. **Standalone Sales tenants** create customers with `SourceCrmAccountId = null` (no CRM dependency).
3. **Quote** may reference `CustomerId` **or** CRM account + immutable buyer snapshot.
4. **SalesOrder** and **SalesContract** require a commercial **Customer** (domain rule for new work; DB column stays nullable until backfill is verified — rule 5.24).
5. **Promotion cutoff** at Quote → SalesOrder: if no `CustomerId`, find-or-create Customer from CRM snapshot, number via `DocumentType.Customer`, publish conversion via **Sales outbox** so CRM can stamp `Account.ConvertedCustomerId` (reuse existing Sprint-7 conversion event semantics where possible).

### 1.3 Product expansion goal
Close the gap vs enterprise CRM/sales (SAP Sales Cloud / Oracle Fusion-style): hierarchy, merge, territory routing, opportunity revenue structure, methodology, quotas/forecast, contracts/call-offs, unified activities, SDR lists, field/survey (optional), deterministic scoring & next-best-action — **extending what already exists**, not rebuilding CRM merge, Activity, or lead scoring from zero.

---

## 2. Codebase corrections (must not re-implement)

| Topic | v2.1 draft risk | Actual / required approach |
|-------|-----------------|----------------------------|
| Project layout | Separate `.Domain` / `.Application` under `src/SalesManagement/` | One project per context: `src/Engagement/IESEnterprise.SalesManagement/...` |
| Merge | Build Merge Accounts/Contacts from scratch | Already present — **audit + gap-fix + weighted scoring + Customer merge** |
| Activity | New `SalesActivity` aggregate | **Extend** existing `Activity` + `RelatedEntityType` + timeline; external-sync metadata |
| Scoring | New parallel score stack / `crm_score_lead` only | **Extend** `LeadScoringService`, fit-score, `OpportunityHealthScorer`; MCP tools on top |
| Forecast | Raw Opportunity SQL + `AccountingCalendar` only | Track 8: **event-fed `SalesPipelineEntry` + reconcile**; exchange rates + stage probability first (21a); calendar = decision |
| Outbox | Assume `IOutboxDispatcher` works in Sales | Wave 0: verify/build **SalesOutboxDispatcher** + worker (Campaign shape); MassTransit EF outbox fails with tenant DB |
| Permissions | `Sales.Customers.Read` | `Customer:Read`, `Customer:Manage`, `Contract:Create`, … |
| Order CustomerId | Non-null DB column immediately | Nullable column → backfill → **domain** requires Customer on new orders/contracts |
| Promotion entrypoint | `CreateOrderOnQuoteAcceptedConsumer` only | Real: `SalesOrderFromAcceptedQuoteCreator`, approve path, `CreateSalesOrderCommand` (standalone) |
| CRM conversion event | Always new `CrmAccountConvertedToCustomer` | CRM already has conversion path — **reuse or name distinctly on purpose** |
| OpportunityLine pricing | CRM references PriceBook | CRM stores Guid + **price snapshot**; Web may call Sales pricing API; **no CRM→Sales project ref** |
| Stage checklists | SalesMethod vs CRM unclear | Prefer **CRM** keyed by stage; static like `StageDocumentRequirements` unless product chooses tenant data |
| Enum mapping | `HasConversion<string>()` | Explicit converters (IConvertible/Sanitize failures) |
| Hub files | Parallel edits | Serial only: `Quote.cs`, `SalesOrder.cs`, `Opportunity.cs`, `ApiClient*.cs`, `GlobalSearchComposer` |

---

## 3. ADRs (intent from v2.1 — clean wording)

Commit formal ADR files under `docs/adr/` during Wave 0 / 15B (fix markdown corruption from draft paste).

| ADR | Decision |
|-----|----------|
| **025** | Golden-record merge: mark loser `Merged` + `MergedIntoId`; re-parent children via outbox; never hard-delete audit history. |
| **026** | `SalesContract` (+ lines, call-off ledger) in Sales, bound to **CustomerId**; `DocumentType.SalesContract`; over-consumption rejected. |
| **027** | Quota plan, forecast, adjustments in Sales; period model per decision 2; rollups + immutable adjustments. |
| **028** | Atomic lease on call-list participants; scoring / NBA are **deterministic read-only** MCP tools with `AgentReportPolicy` redaction. |
| **029** | Sales Customer master + Quote→Order promotion cutoff; standalone Customer create allowed. |

---

## 4. Rules 5.54–5.60 (append after aligning numbers with DECISION_LOG)

| Rule | Meaning |
|------|---------|
| **5.54** | SalesOrder/SalesContract bind to Sales `CustomerId`, not CRM Account as commercial FK. Quote may use Customer **or** CRM + snapshot; conversion promotes Customer + outbox. |
| **5.55** | Idempotent promotion (filtered unique `SourceCrmAccountId`); merges mark Merged and re-parent via events. |
| **5.56** | Opportunity revenue splits sum to 100%; contract call-offs append-only; reject over-consumption. |
| **5.57** | Call-list claim = single atomic SQL conditional update (not read-then-write). |
| **5.58** | Field visit geo only on explicit user action; survey PII under retention + RLS. |
| **5.59** | Scores are deterministic weighted rules + factor breakdown — not opaque LLM scores. |
| **5.60** | Order/Delivery/Billing blocks + credit checks live on Sales Customer; enforce on `Quote.Issue` (when Customer set) and `SalesOrder.Confirm`. |

---

## 5. Wave 0 — SLS-15A (blocks everything)

| # | Work |
|---|------|
| 1 | Confirm Q2C / `feature/sls-quote-to-cash` on main; `Quote.cs` healthy. |
| 2 | Full solution build (incl. Web), architecture 11/11, DataSecurity tests. |
| 3 | **Sales outbox:** implement or verify dispatcher + publisher worker; document publish path. |
| 4 | Confirm `IIdempotentCommand`, `WriteProvenance`. |
| 5 | Inventory hubs: Quote, SalesOrder, creator, approve path, repositories. |
| 6 | RLS notes for `activitylog` / `aiorch`; Activity open-tasks drift note. |
| 7 | DocumentType / numbering fallback for new types; EnterpriseStructure history table (N5). |
| 8 | Commit cleaned ADR-025–029 stubs if not already files. |

**Exit:** Outbox path known; build green; no 15B coding until then.

---

## 6. Detailed sessions — what each builds

### Phase Bridge — Customer master & cutoff

#### SLS-15B-1 — Customer aggregate (Sales only)
**Depends:** Wave 0 · **Does not edit:** Quote / SalesOrder

**Build**
- Domain: `Customer`, `CustomerContact`, `CustomerAddress`; `CustomerNumber`; status; blocks/credit/payment/TRN/currency fields; `SourceCrmAccountId?`.
- Filtered unique index `(TenantId, SourceCrmAccountId)` WHERE NOT NULL.
- `DocumentType.Customer` + numbering.
- EF + migration + RLS (header + join children).
- `ICustomerRepository` / SQL implementation (VO-safe EF.Property pattern).
- Commands/queries: create (standalone), update, contacts/addresses; list/detail (raw SQL if owned collections).
- API `/api/sales/customers`; permissions `Customer:Read|Create|Manage` + tenant backfill.

**Exit:** Standalone create customer works; no Quote/Order schema change yet.

---

#### SLS-15B-2 — Promotion cutoff on Quote / Order
**Depends:** 15B-1 · **Serial:** `Quote.cs`, `SalesOrder.cs`

**Build**
- Nullable `CustomerId` on Quote and SalesOrder.
- Quote still supports CRM account + buyer snapshot.
- `SalesOrderFromAcceptedQuoteCreator` / standalone `CreateSalesOrderCommand`: find-or-create Customer; set on order (and quote when appropriate).
- Domain: new confirms/issues respect Customer when present; toward non-null Customer for new orders (DB still nullable).
- Outbox conversion event → CRM stamps `ConvertedCustomerId` (align with existing conversion).
- Backfill script/policy per **decision 1** (auto vs next-order-only).
- List/detail DTOs expose `CustomerId`.

**Exit:** Accept/approve path yields order **with** Customer when CRM account known; no orphaned dual masters (unique index).

---

#### SLS-15B-3 — Customer UI & search
**Depends:** 15B-2 · **Serial:** ApiClient / GlobalSearch

**Build**
- `Customers.razor`, `CustomerWorkspace.razor` (header, contacts, addresses, linked deals/orders).
- Nav under Sales; GlobalSearch Customer registration.
- `ApiClient` partial for customer APIs.

**Exit:** UI create/list/detail against local API.

---

### Phase 8 — Hierarchy, merge, routing

#### SLS-16a — CRM hierarchy & buying center
**Depends:** Wave 0 · **Parallel OK with 15B**

**Build**
- `ParentAccountId` + cycle guard.
- `AccountTeamMember`, `BuyingCenterRelationship` (BuyingRole enum + converter).
- API + Account UI tabs/sections.

**Exit:** Cycle tests; team/buying center persist.

---

#### SLS-16b — Sales hierarchy & commercial blocks
**Depends:** 15B-2

**Build**
- `ParentCustomerId` + cycle guard.
- `SetCommercialBlocks` / credit enforcement (**Rule 5.60**) on `Quote.Issue` (if Customer set) and `SalesOrder.Confirm`.
- CustomerWorkspace surfaces blocks.

**Exit:** Blocked customer cannot confirm order (test).

---

#### SLS-17a — CRM merge audit + weighted scoring
**Depends:** Wave 0

**Build**
- Audit matrix: do existing merge consumers re-parent Opportunity, Lead, Activity, Campaign enrollment, Quote?
- Gap-fix only where missing.
- Weighted duplicate scoring (name, domain, phone, TRN) on find-duplicate queries.

**Exit:** `docs/SLS-17a-Merge-Audit.md` + scoring API returns ranked matches.

---

#### SLS-17b — Customer merge
**Depends:** 15B-2, 17a

**Build**
- `MergeCustomersCommand`; mark Merged; outbox `CustomerMerged`.
- Consumers re-point Quote/Order/Contract `CustomerId`.
- Merge UI dialog (minimal).

**Exit:** No orphan commercial FKs; audit preserved.

---

#### SLS-18 — Territory routing & SLA aging
**Depends:** Sales outbox

**Build**
- `TerritoryAssignmentRule` + evaluate on Lead created/updated.
- Additive `Lead.SalesTerritoryId` / `OwnerId`.
- `LeadTerritoryAssigned` + CRM consumer.
- SLA aging job (delayed exchange or platform scheduler) for stale New/Assigned leads.

**Exit:** Matching lead gets territory; SLA path testable.

---

### Phase 9 — Revenue engine

#### SLS-19a — Opportunity lines, splits, schedule
**Depends:** Wave 0

**Build**
- CRM: `OpportunityLine` (ProductId Guid + price snapshot — **no PriceBook reference**), `OpportunityRevenueSplit` (100% invariant), `RevenueSchedule`.
- Commands/queries; two-step raw SQL for owned collections.

**Exit:** Split invariant unit test; lines load via API.

---

#### SLS-19b — Competitors + Opportunity UI
**Depends:** 19a · **Serial:** Opportunity UI

**Build**
- `Competitor` / `OpportunityCompetitor`.
- Opportunity tabs: Lines, Splits, Schedule, Competitors.

**Exit:** Tabs save/load without breaking existing opportunity flows.

---

#### SLS-20 — Methodology & stall health
**Depends:** Decision 3 (static vs tenant data)

**Build**
- Stage checklists (Activity Advisor) — CRM, stage-keyed; static dictionary default.
- `StageEnteredAt` / days-in-stage; stall health aligned with `OpportunityHealthScorer`.
- Pipeline/opportunity UI badges + advisor panel.

**Exit:** Mandatory checklist enforced on stage advance (if product requires); stall visible.

---

#### SLS-21a — Rates, stage probability, periods
**Depends:** Wave 0 · **Missing prerequisite in v2.1 draft**

**Build**
- Date-effective **ExchangeRate** (align with FC-4 if present).
- Per-tenant **stage probability** (align with FC-3).
- Period model (**decision 2**): minimal accounting calendar **or** tenant fiscal settings.

**Exit:** Rate-on-date query; probabilities readable; period boundaries for “this quarter”.

---

#### SLS-21b — Quota plans & forecast adjustments
**Depends:** 21a, 18 (for territory quota)

**Build**
- `SalesQuotaPlan`, `QuotaAllocation` (rep and/or territory).
- `SalesForecast`, `ForecastAdjustment`.
- Permissions + APIs.

**Exit:** Plan + allocation + adjustment round-trip.

---

#### SLS-21c — Pipeline projection, reconcile, UI
**Depends:** 21b · **Decision 5: Track 8 projection + reconcile**

**Build**
- Enrich `SalesPipelineEntry` consumers; **reconcile job** vs CRM opportunities.
- Rollups (Pipeline / BestCase / Committed / ClosedWon) using probability + FX.
- `Quotas.razor` / `Forecasts.razor` — unify with existing Forecast UI deliberately.

**Exit:** Idempotent reconcile; forecast explainable from projection + adjustments.

---

### Phase 10 — Contracts

#### SLS-22 — SalesContract spine
**Depends:** 15B-2

**Build**
- `SalesContract`, lines; `DocumentType.SalesContract`.
- Bound to CustomerId; create from quote (promote Customer if needed) or standalone.
- RLS + permissions + APIs.

**Exit:** Activate contract for a Customer.

---

#### SLS-23 — Call-off ledger & UI
**Depends:** 22

**Build**
- Nullable `SalesContractId` on SalesOrder.
- On Confirm: append `ContractCallOffEntry`; reject over-draw / outside dates.
- On Cancel (post-confirm): compensating release.
- 30/60/90 expiry alerts job.
- `Contracts.razor` / `ContractWorkspace.razor`; GlobalSearch.

**Exit:** Over-consumption rejected; cancel restores balance (integration test).

---

### Phase 11 — Activities & field

#### SLS-24 — Extend Activity (no new aggregate)
**Depends:** 15B-2

**Build**
- Extend `RelatedEntityType`: Customer, Quote, SalesOrder, SalesContract.
- External sync metadata columns (provider, external ids) — nullable.
- Timeline component supports new types on workspaces.

**Exit:** Task on SalesOrder appears on timeline; **no** parallel SalesActivity table.

---

#### SLS-25 — Call lists & atomic lease
**Depends:** 24

**Build**
- `CallList` / `CallListParticipant` (CampaignManagement or Sales — pick one BC and stick to it; draft said Campaign).
- Atomic lease SQL (Rule 5.57); concurrency test.
- Outcome logging; optional convert to Lead/Quote via outbox.
- Call list / dialer UI.

**Exit:** Two parallel claims → one winner (test).

---

#### SLS-26 — Surveys & field visits
**Depends:** Decision 6 — **default: defer to Mobile track**

If executed: SurveyTemplate/Question/Response; SalesRoute/FieldVisit; explicit check-in only (5.58); UI.

**Exit:** Either defer note in closeout **or** vertical slice above.

---

### Phase 12 — Intelligence

#### SLS-27 — Deterministic scoring & NBA MCP tools
**Depends:** 20, 24, 23

**Build**
- Extend existing scorers; `ScoreOpportunity` / lead score / `GetSalesNextBestAction` queries with **ScoreFactorDto** breakdown.
- MCP: `sales_score_opportunity`, `sales_get_next_best_action` (and lead score only by extending existing tool names — no duplicate stack).
- Four-way tool sync; `AgentReportPolicy` redaction (no UnitCost/Margin leak).
- UI cards on Lead/Opportunity.

**Exit:** Catalog sync tests green; scores match unit tests; redaction verified.

---

## 7. Parallelism & critical path

```text
Wave 0
  ├─ parallel: 15B-1, 16a, 17a, 19a, 21a
  │
  15B-1 → 15B-2 → 15B-3 → 16b → 22 → 23 → 27     ← critical path
              │
              ├─ 17b, 24
              └─ 18 (needs outbox) → feeds 21b territory quotas

21a → 21b → 21c
19a → 19b
20 anytime after Wave 0 (decision 3)
25 after 24
26 deferred by default
```

**Never parallel-edit:** `Quote.cs`, `SalesOrder.cs`, `Opportunity.cs`, `ApiClient` hubs, `GlobalSearchComposer`.

---

## 8. Open decisions (still required)

| # | Decision | Options |
|---|----------|---------|
| 1 | Customer backfill | Auto-promote all Accounts with Quote/Order **vs** only on next order |
| 2 | Forecast periods | Minimal `AccountingCalendar` **vs** tenant fiscal-year settings |
| 3 | Stage checklists | Static code (like stage document requirements) **vs** per-tenant admin data |
| 4 | CRM-only tenants / OpportunityLine | Free-text product **vs** require Sales catalog Guids |
| 5 | Forecast source | **Confirm Track 8** projection + reconcile overrides draft “raw Opportunity SQL as SoR” |
| 6 | SLS-26 | **Defer to mobile** (recommended) **vs** build now |

---

## 9. Definition of Done (every session)

1. Ports/interfaces before infrastructure.  
2. Commands: `IBusinessUnitScoped` + `[Permission]` + seed + tenant backfill.  
3. Additive nullable schema; non-empty migration `Up()`; apply Model/Pool/IesStrategy.  
4. Cross-context: outbox after save; consumers `ITenantScopedMessage`.  
5. Owned-collection reads: two-step raw SQL into flat DTOs.  
6. RLS + DataSecurity tests updated.  
7. Provenance/audit on merges/adjustments.  
8. Hub serialization discipline.  
9. Domain/handler tests; architecture 11/11; full build including Web.  
10. Docs + `graphify update .`; short session closeout note.

---

## 10. Immediate next step

1. Answer decisions **1–6** (or accept recommended defaults: Track 8 yes; SLS-26 defer; static checklists; next-order-only backfill until proven).  
2. Execute **Wave 0 (SLS-15A)**.  
3. Start **SLS-15B-1** only after outbox path is real.

---

*v2.2 updated detailed plan — v2.1 product intent retained; implementation paths and reuse constraints corrected against the live ClarionSphere codebase.*
