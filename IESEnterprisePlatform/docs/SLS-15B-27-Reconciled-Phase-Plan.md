# SLS-15B → SLS-27 — Reconciled Phase Plan

**Status:** Direction locked against live codebase (v7–v16, Productivity Gap plan, Dec 19 graph report)  
**Supersedes:** Draft v2.1 layout/path assumptions where they conflict with the repo  
**Solution root:** `IESEnterprisePlatform/`  
**Sales context path:** `src/Engagement/IESEnterprise.SalesManagement/` (single project; Domain / Application / Infrastructure folders — rule 5.14)  
**Permission convention:** `Resource:Action` (e.g. `Customer:Read`, `Contract:Create`) — not `Sales.Customers.Read`

---

## 1. Draft vs codebase (do not re-implement)

| Draft assumption | Actual codebase | Correction |
|------------------|-----------------|------------|
| Separate `.Domain` / `.Application` projects under `src/SalesManagement/` | One project per context with folder layers (rule 5.14), e.g. `src/Engagement/IESEnterprise.SalesManagement/Domain/Aggregates/` | Rewrite every primer path before coding |
| SLS-17 builds Merge Accounts/Contacts from scratch | Graph already has `MergeAccountsCommand`, `MergeContactsCommand`, `FindDuplicateAccountsQuery`, `AddAccountMergedIntoField` / `AddContactMergedIntoField` migrations | Shrink SLS-17 to audit existing merge, weighted scoring, Customer merge |
| SLS-24 creates new `SalesActivity` aggregate | `ActivityLog` has `Activity` (Task/Call/Meeting/Note + WhatsApp), `ActivityTimeline`, `GetMyOpenTasks` | Extend `Activity`: add `Customer`, `Quote`, `SalesOrder`, `SalesContract` to `RelatedEntityType` + external-sync metadata. **No parallel aggregate** |
| SLS-27 builds scoring from scratch | `LeadScoringService`, `LeadFitScoreFeature`, `GetLeadFitScoreSuggestionQuery`, `OpportunityHealthScorer` exist | Extend existing scorers; expose via MCP. No second `crm_score_lead` |
| SLS-21 anchors forecasts to `AccountingCalendar` + raw Opportunity SQL | No `AccountingCalendar`; only `FiscalCalendarType` on ledger. Track 8: event-fed `SalesPipelineEntry` + reconcile, stage probability, exchange-rate table, territory rollup, quota | Add **SLS-21a** prerequisite; follow Track 8 |
| `IOutboxDispatcher` publishing from Sales in 15B/17/18/23 | Sales historically had no outbox; MassTransit outbox fails with tenant-resolved connections | Wave 0: verify/build `SalesOutboxDispatcher` + publisher worker (`CampaignOutboxDispatcher` shape) |
| Permissions like `Sales.Customers.Read` | Project uses `Resource:Action` | `Customer:Read`, `Customer:Manage`, `Contract:Create`, … |
| `SalesOrder` requires non-null `CustomerId` | Existing orders/quotes only have `AccountId` (rule 5.24 additive) | Nullable column → backfill → domain non-null for **new** orders only; keep DB nullable until verified |
| Promote at `CreateOrderOnQuoteAcceptedConsumer` | Real names: `SalesOrderFromAcceptedQuoteCreator`, `CreateSalesOrderFromAcceptedQuoteCommand`; also `CreateSalesOrderCommand` (standalone) | Read those files first; standalone orders take `CustomerId` too |
| New event `CrmAccountConvertedToCustomer` | CRM already has `Account.ConvertToCustomer()` and `AccountConvertedToCustomer` (Sprint 7) | Reuse deliberately or name a distinct event |
| SLS-19 `OpportunityLine` priced from `PriceBook` | PriceBook is Sales; CRM must stay independent of Sales (ADR-029) | CRM stores `ProductId` Guid + price snapshot; UI calls Sales pricing endpoint; **no CRM→Sales project reference** |
| SLS-20 primer extends `SalesMethod` but file list says CRM | Inconsistent. `StageDocumentRequirements` is static in CRM (v10 §5.27) | Checklists in CRM keyed by Opportunity stage; per-tenant data = product decision |
| Rule cites 5.5 migrations / 5.33–5.37 raw SQL | v14/v16: 5.5 = repository naming; migration non-empty = 5.9/5.13; raw SQL = 5.33/5.35–5.37 | Align numbers with `DECISION_LOG` before appending 5.54–5.60 |
| Enums via `HasConversion<string>()` | Crashes (`Convert.ChangeType` / IConvertible) | Explicit `ValueConverter` for every new enum |

---

## 2. Wave 0 — Gate and hygiene (SLS-15A)

**One session. Blocks all phases below.**

1. Merge or confirm `feature/sls-quote-to-cash` on `main`. Verify `Quote.cs` restore and any `AiToolRegistry` local residual (SLS-14 closeout).
2. Full `dotnet build` (including Web), architecture tests 11/11, `DataSecurity.Tests`, then `graphify update .`.
3. Verify **from source files**, not docs alone:
   - `SalesOutboxDispatcher` + worker exist (or implement Campaign-shaped equivalent).
   - `IIdempotentCommand` and `WriteProvenance` exist.
   - RLS status of `activitylog` and `aiorch`.
   - Current shapes of `Quote`, `SalesOrder`, creator, consumers.
4. Reconcile `IActivityRepository.GetOpenTasksForUserAsync` drift.
5. Confirm EnterpriseStructure migration-history table name (N5) before `DocumentType.Customer`.
6. Existing tenants: `DocumentNumberingConfig` rows for new document types, or safe allocator fallback.

**Exit criteria:** green build, outbox path decided, hub files inventoried, no silent outbox no-op for Sales.

---

## 3. Revised phases

Sessions with a/b/c suffixes are split so each is one build-and-verify loop.

### Phase 8 — Customer master, hierarchy, merge, routing

| Session | Scope | Depends on |
|---------|--------|------------|
| **15B-1** | `Customer` / `CustomerContact` / `CustomerAddress` in Sales (standalone aggregate). `DocumentType.Customer`, filtered unique index on `SourceCrmAccountId`, RLS (direct + join-based), permissions + tenant backfill, repo + endpoints. **Does not** touch Quote/Order yet | Wave 0 |
| **15B-2** | Nullable `CustomerId` on Quote and SalesOrder. Quote keeps CRM account + buyer snapshot. Promotion at order creation (idempotent find-or-create). `SalesOutbox` event; CRM consumer stamps `Account.ConvertedCustomerId`; backfill script for existing orders. Block/credit hooks. Hub files `Quote.cs` / `SalesOrder.cs` edited **serially** | 15B-1 |
| **15B-3** | `Customers.razor`, `CustomerWorkspace.razor`, `GlobalSearchComposer`, `ApiClient` (serial hub) | 15B-2 |
| **16a** (CRM) | `ParentAccountId` + cycle guard, `AccountTeamMember`, `BuyingCenterRelationship` | Wave 0 (parallel with 15B) |
| **16b** (Sales) | `ParentCustomerId`, `SetCommercialBlocks`, enforcement in `Quote.Issue()` and `SalesOrder.Confirm()` (Rule 5.60) | 15B-2 |
| **17a** | Audit existing CRM merge: do `AccountMerged` / `ContactMerged` consumers re-parent Opportunities, Leads, Activities, Campaign enrollments, Quotes? Add weighted duplicate scoring | Wave 0 |
| **17b** | `MergeCustomersCommand`, `CustomerMerged` consumers (Quotes, Orders, Contracts) | 15B-2, 17a |
| **18** | `TerritoryAssignmentRule`, routing consumer, `LeadTerritoryAssigned`, CRM consumer. Additive `Lead.SalesTerritoryId` and `OwnerId`. SLA aging via delayed-exchange plugin | `SalesOutbox` |

### Phase 9 — Revenue engine

| Session | Scope | Depends on |
|---------|--------|------------|
| **19a** | CRM `OpportunityLine`, `OpportunityRevenueSplit` (100% invariant), `RevenueSchedule` | Wave 0 |
| **19b** | `Competitor` / `OpportunityCompetitor`, `OpportunityDetail` tabs (serial hub) | 19a |
| **20** | Stage checklists (Activity Advisor), `StageEnteredAt`, stall health — **decision 3** | — |
| **21a** | Date-tracked `ExchangeRate` table, per-tenant stage probability, period calendar (**decision 2**). Prerequisite missing from draft | Wave 0 |
| **21b** | `SalesQuotaPlan` / `QuotaAllocation` (rep and/or territory), `SalesForecast`, `ForecastAdjustment` | 21a, 18 |
| **21c** | Enriched event-fed `SalesPipelineEntry` + reconcile job, rollups, `Quotas.razor` / `Forecasts.razor`. Reconcile with existing `Forecast.razor` / `GetForecastQuery` | 21b |

### Phase 10 — Contracts

| Session | Scope | Depends on |
|---------|--------|------------|
| **22** | `DocumentType.SalesContract`, aggregates, Quote→Contract, RLS | 15B-2 |
| **23** | Call-off ledger on `SalesOrder.Confirm` / `Cancel`, over-consumption guard, expiry alerts, UI | 22 |

### Phase 11 — Activities and field work

| Session | Scope | Depends on |
|---------|--------|------------|
| **24** | Extend `Activity` + `ActivityTimeline` (new related entity types, external-sync metadata). **No new aggregate** | 15B-2 |
| **25** | `CallList` / `CallListParticipant` with atomic lease claim + concurrency test | 24 |
| **26** | Surveys and field visits — **recommend defer to Mobile Extension track (decision 6)** | — |

### Phase 12 — Scoring / agents

| Session | Scope | Depends on |
|---------|--------|------------|
| **27** | Deterministic scoring queries extending existing scorers; `sales_score_opportunity`; `sales_get_next_best_action`; four-way tool sync; `AgentReportPolicy` redaction | 20, 24, 23 |

---

## 4. Parallelism and critical path

**After Wave 0 (mutually independent):** 15B-1, 16a, 17a, 19a, 21a.

**After 15B-2:** 16b, 17b, 22, 24.

**Serial hubs (never parallel):** `ApiClient.cs`, `Quote.cs`, `SalesOrder.cs`, `Opportunity.cs`.

**Recommended critical path:**

```text
Wave 0 → 15B-1 → 15B-2 → 15B-3 → 16b → 22 → 23 → 27
```

---

## 5. Open decisions (need owner input)

| # | Topic | Options |
|---|--------|---------|
| **1** | Customer backfill | Auto-promote every Account that already has a Quote or SalesOrder, **or** only on next order? |
| **2** | Calendar | Minimal `AccountingCalendar` in EnterpriseStructure, **or** simple tenant fiscal-year setting for forecasts? |
| **3** | Stage checklists | Keep static in code (like `StageDocumentRequirements`), **or** per-tenant data (needs admin UI)? |
| **4** | CRM-only tenants | Are `OpportunityLine` product refs optional free text, or require Sales catalog? |
| **5** | Forecast source | Confirm Track 8 (event-fed projection + reconcile) **overrides** draft raw SQL over Opportunity. Dashboard avoided that projection in #47 — reconcile job must be solid. |
| **6** | SLS-26 | Defer surveys/field visits to Mobile Extension track? |

---

## 6. Definition of Done (corrected)

Retain the draft’s ten criteria, with these hard rules:

1. **Permissions:** `Resource:Action` only.
2. **Enums:** explicit `ValueConverter` instances — never bare `HasConversion<string>()` on enums.
3. **Cross-context messages:** consumers use `ITenantScopedMessage` (without it, `TenantContextConsumeFilter` silently no-ops → wrong-tenant write risk).
4. **DbContext:** no `Task.WhenAll` on a shared DbContext.
5. **Migrations:** apply to Model, Pool, and IesStrategy; open every `Up()`; non-empty migrations (5.9/5.13).
6. **Hub files:** provide real source files before coding any change to `Quote.cs`, `SalesOrder.cs`, `Opportunity.cs`, `ApiClient.cs`.
7. **Additive schema:** new FKs nullable until backfill verified (rule 5.24).
8. **Paths:** single SalesManagement project folders — never invent parallel Domain projects.
9. **Outbox:** Sales publishes only through verified `SalesOutboxDispatcher` (or documented no-op exception).
10. **Architecture tests / DataSecurity:** green before session closeout.

---

## 7. ADR / docs hygiene

- Clean ADR-027–029 markdown before commit (remove embedded “Use code with caution”, fix mermaid placeholders).
- Align rule numbers with `DECISION_LOG` / `CODE_RULES_SLS.md` before appending 5.54–5.60.
- Related ADRs already on main: ADR-021 (pricing), ADR-022 (GCC currency/tax), ADR-023 (SO/commission), ADR-024 (public accept / autonomy).

---

## 8. Immediate next step

Execute **Wave 0 (SLS-15A)** gate checklist §2. Do not start 15B-1 until outbox path and hub inventory are confirmed.

---

*Generated from codebase-reconciled plan (Dec 2026). Prefer source and graph over draft primers when they disagree.*
