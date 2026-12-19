# SLS-15B → SLS-27 — Detailed Session Build Specs

**Companion to:** [SLS-15B-27-Reconciled-Phase-Plan.md](./SLS-15B-27-Reconciled-Phase-Plan.md)  
**Purpose:** For each session, state *what is built* (domain, persistence, application, API, UI, tests, exit checks)—not only headlines.  
**Paths:** All Sales work under `src/Engagement/IESEnterprise.SalesManagement/` unless noted. CRM under `src/Engagement/IESEnterprise.CustomerRelationship/` (or current CRM project path in solution). Activity under ActivityLog.  
**Permissions:** `Resource:Action`. **Enums:** explicit `ValueConverter<TEnum, string>`. **Messages:** `ITenantScopedMessage` on cross-context events.

---

## Wave 0 — SLS-15A (Gate)

### Goal
Unblock every later session. No feature delivery required beyond plumbing verification and any missing Sales outbox.

### Build / verify

| Area | Deliverable |
|------|-------------|
| Branch | Confirm `feature/sls-quote-to-cash` merged (or equivalent) on `main`; `Quote.cs` is the restored single source of truth (no partial tax/currency ambiguity). |
| Build | `dotnet build` solution including Web; architecture tests 11/11; `DataSecurity.Tests` green. |
| Graph | `graphify update .` after inventory. |
| Sales outbox | **If missing:** implement `SalesOutboxDispatcher` + background publisher worker modeled on `CampaignOutboxDispatcher` (tenant-resolved connection, not MassTransit EF outbox). Wire into `SqlServerSalesOrderRepository` / Quote repository `AddAsync`/`UpdateAsync` after `SaveChanges`. **If present:** document path and prove a test event is published. |
| Platform | Confirm `IIdempotentCommand` and `WriteProvenance` types exist and are usable from Sales handlers. |
| RLS audit | Document RLS policy status for `activitylog` and `aiorch` schemas (present / missing / join-based). |
| Hub inventory | Snapshot current public surface of: `Quote.cs`, `SalesOrder.cs`, `SalesOrderFromAcceptedQuoteCreator`, `CreateSalesOrderCommand`, `ApproveQuoteHandler`, `SqlServerSalesOrderRepositories.cs`. |
| Activity | Note drift on `IActivityRepository.GetOpenTasksForUserAsync` (signature vs implementations). |
| Document numbering | Confirm EnterpriseStructure migration history table name (N5). Confirm allocator fallback when `DocumentNumberingConfig` row missing for a new `DocumentType`. |

### Exit criteria
- Green build + tests.  
- Written note: “Sales publishes domain events via ___” (dispatcher type + worker).  
- Hub file list attached to session closeout.  
- **Do not start 15B-1 until this is done.**

---

## Phase 8 — Customer master, hierarchy, merge, routing

### SLS-15B-1 — Customer aggregate (Sales only)

**Depends on:** Wave 0  
**Does not touch:** `Quote.cs`, `SalesOrder.cs`

#### Domain
- Aggregate `Customer` (`CustomerId` value object): `TenantId`, `BusinessUnitId`, `CustomerNumber`, `LegalName`, `TradingName?`, `Status` (Active/Inactive/Blocked — explicit converter), `SourceCrmAccountId?` (Guid), commercial flags placeholders (nullable for 16b), audit timestamps.
- Owned/related: `CustomerContact` (name, email, phone, isPrimary), `CustomerAddress` (type, lines, city, country, isDefault).
- Factory: `Customer.Create(...)`, `Customer.CreateFromCrmAccount(accountId, snapshot fields)`.
- Invariant: at most one primary contact; filtered uniqueness of `SourceCrmAccountId` per tenant when not null.

#### Persistence
- EF configurations in Sales; tables in `sales` schema: `Customers`, `CustomerContacts`, `CustomerAddresses`.
- Migration: create tables + filtered unique index `UX_Customers_TenantId_SourceCrmAccountId` WHERE `SourceCrmAccountId IS NOT NULL`.
- RLS: extend `sales.TenantAccessPolicy` — direct `TenantId` on `Customers`; join-based for contacts/addresses.
- Repository: `ICustomerRepository` / `SqlServerCustomerRepository` (EF.Property value-object pattern, not `EF.Property<Guid>` on VOs).

#### Application / API
- Commands: `CreateCustomerCommand`, `UpdateCustomerCommand`, `AddCustomerContactCommand`, `SetPrimaryContactCommand` (names flexible; permissions `Customer:Create` / `Customer:Manage`).
- Queries: `GetCustomerDetailQuery`, `ListCustomersByBusinessUnitQuery` (raw SQL if owned collections — rules 5.33/5.35–5.37).
- Endpoints: `MapCustomerEndpoints` under `/api/sales/customers`.
- `DocumentType.Customer` + seed/allocator path for `CustomerNumber`.
- Permission seed + **existing-tenant backfill** for `Customer:Read` / `Customer:Create` / `Customer:Manage`.

#### Tests / DoD
- Unit: create customer, primary contact invariant, unique SourceCrmAccountId behavior.  
- Migration `Up()` non-empty; apply Model/Pool/IesStrategy.  
- No Quote/Order column changes in this session.

---

### SLS-15B-2 — Wire Customer into Quote / SalesOrder + promotion

**Depends on:** 15B-1  
**Serial hubs:** `Quote.cs`, `SalesOrder.cs` (one editor at a time)

#### Schema / domain
- Add nullable `CustomerId` (Guid?) on `Quote` and `SalesOrder` (rule 5.24). **Do not** make DB non-null.
- Quote continues to carry CRM `AccountId` + buyer snapshot fields as today.
- Domain rules for **new** flows:
  - Standalone `CreateSalesOrderCommand`: accept optional/required `CustomerId` per product decision; prefer resolve-or-create.
  - `SalesOrderFromAcceptedQuoteCreator` / `CreateFromAcceptedQuote`: idempotent **find-or-create Customer** from quote’s CRM account when `CustomerId` null; set on order (and optionally back-write on quote).
- Block/credit hooks: interface stubs or thin checks called from `Quote.Issue()` / `SalesOrder.Confirm()` only if flags already present; full commercial blocks may wait for 16b.

#### Integration events
- Publish via **Sales outbox** when a Customer is first created from CRM account (reuse `AccountConvertedToCustomer` semantics **or** a distinctly named Sales event — document choice; do not invent a conflicting CRM event).
- CRM consumer (if needed): stamp `Account.ConvertedCustomerId` when Sales emits promotion — only if not already set by existing Sprint 7 path.

#### Backfill
- SQL/script: for existing SalesOrders (and Quotes if desired) with `AccountId` and null `CustomerId`, create/link Customer per **decision 1** (auto-all vs next-order-only).
- Document script location under `docs/` or `deploy/`.

#### Application
- Update `CreateSalesOrderCommand`, `SalesOrderFromAcceptedQuoteCreator`, approve path if needed.
- Queries: include `CustomerId` on list/detail DTOs.

#### DoD
- Approve / accept quote path creates SO **with** Customer when account known.  
- Existing rows remain valid with null CustomerId until backfill.  
- Outbox message observable for at least one promotion path.

---

### SLS-15B-3 — Customer UI + search + ApiClient

**Depends on:** 15B-2  
**Serial hub:** `ApiClient` (partial class preferred)

#### Web
- `Customers.razor` — list by BU (grid: number, legal name, status, source account).
- `CustomerWorkspace.razor` — header, contacts, addresses, linked quotes/orders (IDs or counts), commercial summary placeholders.
- Nav: Sales → Customers (MainLayout / sales menu).
- `GlobalSearchComposer`: register Customer type if pattern exists for Quote/Order.

#### Client
- `ApiClient.Customers.cs` (partial): list, get, create, update, add contact.

#### DoD
- Interactive list + detail against local Aspire; create customer round-trip.  
- Permissions enforced on API.

---

### SLS-16a — CRM hierarchy & buying center

**Depends on:** Wave 0  
**Parallel with:** 15B-*

#### Domain / schema (CRM)
- `Account.ParentAccountId` (nullable Guid) + **cycle guard** on set (reject self/ancestor loops).
- `AccountTeamMember` (AccountId, UserId, role enum with explicit converter, effective dates).
- `BuyingCenterRelationship` (AccountId, ContactId, BuyingRole enum with explicit converter, influence notes).

#### Application / API / UI
- Commands/queries for parent, team members, buying roles.
- Account detail UI: hierarchy breadcrumb or parent picker; team tab; buying center tab (minimal viable).

#### DoD
- Cycle guard unit tests.  
- Migration + RLS consistent with CRM account tables.

---

### SLS-16b — Sales customer hierarchy & commercial blocks

**Depends on:** 15B-2

#### Domain
- `Customer.ParentCustomerId` + cycle guard (mirror 16a).
- `SetCommercialBlocks` (credit hold, order block, reason codes) on Customer.
- **Rule 5.60:** `Quote.Issue()` and `SalesOrder.Confirm()` call block evaluation; throw domain exception with clear message when blocked.

#### API / UI
- Endpoints to set/clear blocks; surface on CustomerWorkspace.

#### DoD
- Integration-style test: blocked customer cannot confirm order.  
- Hierarchy cycle tests.

---

### SLS-17a — Audit CRM merge + weighted duplicate scoring

**Depends on:** Wave 0  
**Does not build merge from scratch**

#### Audit deliverable (doc + code fixes only if gaps)
Trace `MergeAccountsCommand` / `MergeContactsCommand` and consumers:

| Entity | Must re-parent / soft-retire survivor? | Status (fill in session) |
|--------|------------------------------------------|---------------------------|
| Opportunity | | |
| Lead | | |
| Activity | | |
| Campaign enrollment | | |
| Quote (Sales) | | |

Fix only proven gaps; do not rewrite working merge.

#### Scoring
- Weighted duplicate scoring for accounts/contacts (name, email, phone, tax id weights configurable or constant table).
- Extend `FindDuplicateAccountsQuery` / contact equivalent; return score + matched fields.

#### DoD
- Written audit matrix in `docs/SLS-17a-Merge-Audit.md`.  
- Scoring query returns ranked candidates in API test.

---

### SLS-17b — Customer merge

**Depends on:** 15B-2, 17a

#### Build
- `MergeCustomersCommand` (survivor/victim, actor, reason).
- Domain: soft-retire victim, re-point `SourceCrmAccountId` rules, transfer contacts/addresses policy.
- Consumers on `CustomerMerged` (`ITenantScopedMessage`): re-point Quotes, SalesOrders, SalesContracts `CustomerId` from victim → survivor.
- Outbox publish from Sales.

#### DoD
- Merge leaves no orphan order CustomerIds pointing at retired customer.  
- Idempotent re-run safe.

---

### SLS-18 — Territory routing & SLA aging

**Depends on:** Sales outbox (Wave 0)

#### Build
- `TerritoryAssignmentRule` (tenant, priority, match criteria: region/industry/product family as available fields).
- Routing consumer: on Lead created/updated (CRM event), assign `Lead.SalesTerritoryId` and optionally `OwnerId` (additive nullable columns on Lead).
- Event `LeadTerritoryAssigned` (`ITenantScopedMessage`) + CRM consumer if ownership lives in CRM.
- SLA aging job: delayed-exchange (or existing scheduler pattern) to escalate open leads past SLA.

#### DoD
- New lead matching a rule gets territory.  
- Additive Lead columns nullable; no CRM↔Sales project reference leak beyond messages.

---

## Phase 9 — Revenue engine

### SLS-19a — Opportunity lines, revenue split, schedule

**Depends on:** Wave 0  
**Constraint:** No CRM project reference to Sales; `ProductId` is Guid + **price snapshot** fields on the line. UI may call Sales `/api/sales/pricing/simulate` from Web only.

#### Domain (CRM)
- `OpportunityLine`: description, quantity, unit price snapshot, currency, ProductId?, sort order.
- `OpportunityRevenueSplit`: splits by user/team with **sum = 100%** invariant.
- `RevenueSchedule`: dates + amounts linked to opportunity (and optionally lines).

#### Persistence / API
- Migration + explicit enum converters if any.  
- Commands/queries for CRUD lines, set splits (reject ≠100%), schedule entries.

#### DoD
- Unit test: split invariant.  
- Opportunity detail can load lines via API.

---

### SLS-19b — Competitors + Opportunity UI tabs

**Depends on:** 19a  
**Serial hub:** Opportunity detail UI

#### Build
- `Competitor` catalog (tenant-scoped) and `OpportunityCompetitor` link (strength, notes, win/loss).
- Opportunity workspace tabs: Lines, Revenue split, Schedule, Competitors (wire 19a data).

#### DoD
- Tabs render and save without breaking existing opportunity edit flows.

---

### SLS-20 — Stage checklists & stall health

**Depends on:** — (decision 3)  
**Placement:** CRM (not SalesMethod unless decision says otherwise)

#### Build
- Stage checklists for Activity Advisor:
  - **If static (like `StageDocumentRequirements`):** code dictionary stage → required activity types / checklist items.
  - **If per-tenant data:** entities + admin API/UI (larger).
- `StageEnteredAt` on Opportunity (or stage history table) when stage changes.
- Stall health: rule or scorer input using days-in-stage (align with `OpportunityHealthScorer` if present).

#### DoD
- Advisor surfaces checklist for current stage.  
- Stall signal visible on opportunity health UI or API.

---

### SLS-21a — Exchange rates, stage probability, period calendar

**Depends on:** Wave 0  
**Prerequisite the draft omitted**

#### Build
- **ExchangeRate** table (Sales or shared Finance as existing FC-4 work dictates): from/to currency, rate, **effective date**, tenant scope; query “rate on date”.
- **Per-tenant stage probability** config (extend FC-3 if already present): stage → probability; used by forecast.
- **Period calendar (decision 2):** either minimal `AccountingCalendar` in EnterpriseStructure **or** tenant fiscal-year settings (start month, periods). Document choice in ADR snippet.

#### DoD
- Can resolve rate for a historical date.  
- Stage probabilities readable per tenant.  
- Period boundaries queryable for “this quarter”.

---

### SLS-21b — Quota plans & forecast adjustments

**Depends on:** 21a, 18 (territory for territory-based quota)

#### Build
- `SalesQuotaPlan` / `QuotaAllocation` (rep and/or territory, period, amount, currency).
- `SalesForecast` aggregate or projection header + `ForecastAdjustment` (manual uplift/down).
- Commands/queries; permissions `Quota:Manage`, `Forecast:Read`, etc.

#### DoD
- Create plan, allocate to rep/territory, list by period.

---

### SLS-21c — Pipeline projection, reconcile, quota/forecast UI

**Depends on:** 21b  
**Forecast source (decision 5):** Track 8 — **event-fed `SalesPipelineEntry` + reconcile job**, not raw Opportunity SQL as system of record.

#### Build
- Enrich `SalesPipelineEntry` consumers (opportunity/value/stage/territory/currency fields as needed).
- **Reconcile job:** compare projection vs CRM opportunities; repair drift; log metrics (Dashboard historically avoided sole reliance on projection — job must be trustworthy).
- Rollups by period/territory/rep using stage probability + exchange rates from 21a.
- UI: `Quotas.razor`, `Forecasts.razor`; reconcile with existing `Forecast.razor` / `GetForecastQuery` (extend or replace deliberately—no duplicate competing screens).

#### DoD
- Reconcile run is idempotent.  
- Forecast numbers explainable from projection + adjustments + rates.

---

## Phase 10 — Contracts

### SLS-22 — Sales contract spine

**Depends on:** 15B-2

#### Domain
- `SalesContract` aggregate: number (`DocumentType.SalesContract`), CustomerId, source QuoteId?, status (Draft/Active/Expired/Cancelled — explicit converter), value, currency, effective/expiry dates, lines or terms as required for call-off.
- Factory from Accepted Quote (optional path) and standalone.

#### Persistence / API
- Tables + RLS (tenant + join for lines).  
- Endpoints CRUD + activate.  
- Permissions `Contract:Read` / `Contract:Create` / `Contract:Manage` + tenant backfill.

#### DoD
- Create contract from quote or blank; list by BU.

---

### SLS-23 — Call-off ledger & guards

**Depends on:** 22

#### Build
- On `SalesOrder.Confirm`: if linked to contract, post **call-off** consumption to ledger (quantity/value).
- On `SalesOrder.Cancel` (when previously confirmed): reverse or release consumption.
- **Over-consumption guard:** reject confirm that exceeds remaining contract commitment.
- Expiry alerts: job or query for contracts nearing/past expiry.
- UI: contract detail shows consumed vs remaining; orders linked.

#### Outbox
- Contract-related events via Sales outbox if consumers exist outside Sales.

#### DoD
- Cannot confirm order that over-draws contract.  
- Cancel restores availability.

---

## Phase 11 — Activities and field work

### SLS-24 — Extend Activity (no new aggregate)

**Depends on:** 15B-2

#### Build
- Extend `RelatedEntityType` (ActivityLog): add `Customer`, `Quote`, `SalesOrder`, `SalesContract` (explicit converter update).
- External-sync metadata on Activity (e.g. external system id, last synced at, source) — nullable additive columns.
- `ActivityTimeline` component: filter/display for new related types.
- API: allow create/list activities against new related types; permissions unchanged pattern (`Activity:Create`, etc.).

#### DoD
- Create task linked to SalesOrder; appears on timeline.  
- **No** `SalesActivity` aggregate introduced.

---

### SLS-25 — Call lists & atomic lease

**Depends on:** 24

#### Build
- `CallList` / `CallListParticipant` (Sales or ActivityLog—prefer Sales if commercial; Activity if pure work queue).
- **Atomic lease claim:** single participant claimed by agent with concurrency token / row version; competing claim fails.
- Concurrency **unit/integration test** proving only one winner under parallel claims.

#### DoD
- Test is red without lease logic, green with it.

---

### SLS-26 — Surveys & field visits (optional / defer)

**Depends on:** —  
**Recommendation (decision 6):** defer to Mobile Extension track.

If not deferred:
- Survey definitions + responses linked to Customer/Visit.
- Field visit aggregate or Activity subtype with geo/check-in metadata.
- Mobile-oriented API contracts.

#### DoD
- Explicit skip note in closeout **or** minimal vertical slice above.

---

## Phase 12 — Scoring / agents

### SLS-27 — Deterministic scoring & MCP tools

**Depends on:** 20, 24, 23

#### Build
- **Extend** `LeadScoringService` / `OpportunityHealthScorer` / fit-score features — do not add parallel `crm_score_lead`.
- Deterministic query APIs: inputs in, score + reasons out (no LLM required for score).
- MCP tools: `sales_score_opportunity`, `sales_get_next_best_action` (catalog + registry + sync tests — four-way tool sync pattern used elsewhere).
- `AgentReportPolicy` redaction for PII fields in tool outputs.

#### DoD
- Tool catalog lists new tools; source scanner/sync test green.  
- Score endpoint matches scorer unit tests.

---

## Cross-cutting implementation rules (every session)

1. Read real hub files before editing `Quote.cs`, `SalesOrder.cs`, `Opportunity.cs`, `ApiClient*.cs`.  
2. Migrations: open every `Up()`; apply Model, Pool, IesStrategy.  
3. No `Task.WhenAll` on one DbContext instance.  
4. Cross-context consumers: `ITenantScopedMessage`.  
5. Prefer additive nullable columns; enforce stricter rules in domain for new writes only.  
6. Long files: prefer local apply / partials over agent-truncated pushes when historically problematic (`Quote.cs`).  
7. Session closeout: short `docs/SLS-XX-Closeout.md` with files touched, migration names, open follow-ups.

---

## Suggested order of execution

```text
Wave 0 (15A)
  ├─► 15B-1 → 15B-2 → 15B-3 → 16b → 22 → 23 → 27     (critical path)
  ├─► 16a, 17a, 19a, 21a                               (parallel after Wave 0)
  ├─► 17b, 24 after 15B-2
  ├─► 18 after outbox; 21b after 21a+18; 21c after 21b
  └─► 20 anytime after Wave 0 (decision 3); 25 after 24; 26 deferred
```

---

*Detail companion to the reconciled phase plan. Prefer this file for “what to build”; prefer the phase plan for dependencies and decisions.*
