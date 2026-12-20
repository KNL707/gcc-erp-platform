# IES Enterprise Platform (ClarionSphere) — Sales Customer Master & Sales Expansion
## Consolidated Detailed Plan v3.0 (SLS-15A → SLS-27)

| | |
|--|--|
| **Version** | v3.0 — supersedes v2.1 (master draft), v2.2 (Updated Detailed Plan), Reconciled Phase Plan and Session Build Specs |
| **Date** | 2026-12-19 |
| **Baseline** | SLS-01–SLS-15 complete (Q2C, GCC scale/tax, public accept, SalesOrder, commission, MCP guardrails) |
| **Sales path** | `src/Engagement/IESEnterprise.SalesManagement/` — one project, `Domain/Application/Infrastructure` folders (rule 5.14) |
| **CRM path** | `src/Engagement/IESEnterprise.CustomerRelationship/` |
| **Permissions** | `Resource:Action` (`Customer:Read`) — confirm exact style against `SystemRoleSeeder` in Wave 0 |
| **Enums** | Explicit `ValueConverter<TEnum,string>` only — never bare `HasConversion<string>()` |
| **Money** | `decimal(18,4)` storage + `Money` per-currency scale (ADR-022: BHD/KWD/OMR = 3 dp) |

**What v3.0 is:** the three reconciled documents fixed the layout and reuse problems of v2.1 but, in doing so, silently dropped a number of v2.1 requirements and introduced a few internal contradictions. This version (a) audits every v2.1 requirement against them (§1), (b) lists the contradictions (§2), and (c) restores everything into one self-contained spec with per-session tests, migrations, permissions, events and primers.

---

## 1. Coverage audit — v2.1 requirement → reconciled docs → v3.0 resolution

Legend: ✅ carried correctly · ⚠️ carried partially/weakened · ❌ dropped

| # | v2.1 requirement | Status in reconciled docs | v3.0 resolution |
|---|---|---|---|
| 1 | Customer fields: `TaxRegistrationNumber`, `CurrencyCode`, `PaymentTerms`, `CreditLimit decimal(18,4)`, `OrderBlock/DeliveryBlock/BillingBlock` | ⚠️ Specs 15B-1 list only "placeholders"; Updated plan lists loosely | All columns created in **15B-1** (blocks default false); 16b adds behaviour only (§6) |
| 2 | TRN validated per GCC rules (ADR-009/022) | ❌ | Added to 15B-1 domain + tests |
| 3 | Quote buyer snapshot `ProspectName/ProspectEmail/ProspectTrn` | ⚠️ Specs say "as today" — unverified | Wave 0 verifies; 15B-2 adds if absent (immutable) |
| 4 | Standalone (CRM-less) Quote: `Quote.AccountId`/contact must be nullable, buyer contact via `CustomerContactId` | ❌ | 15B-2 |
| 5 | Zero-CRM E2E test: Customer → Quote → SalesOrder with no CRM rows | ❌ (only unit tests) | 15B-2 test |
| 6 | CRM migration `AddAccountConvertedCustomerId` + CRM consumer stamp | ⚠️ "if needed" | Explicit in 15B-2 |
| 7 | Idempotent promotion under concurrency (unique filtered index) | ⚠️ | Concurrency test added |
| 8 | **Architecture test: Sales must not reference CRM (and vice-versa)** — "zero direct dependency" | ❌ | New arch tests in 15B-2 (target ≥ 14 tests) |
| 9 | Decoupling audit: cross-context SQL joins in Sales reports/composers/dashboard that read `crm.*` | ❌ | Wave 0 audit + 15B-3 fix |
| 10 | Modules independently sellable (feature gating / graceful degradation) | ❌ | Decision 10; 15B-3 graceful degradation |
| 11 | Credit-exposure definition for `CreditLimit` check | ❌ | Decision 9 |
| 12 | Delivery/Billing/Order block enforcement on `Quote.Issue` & `SalesOrder.Confirm` | ⚠️ Specs 16b mention "credit hold, order block" only | All three blocks; DeliveryBlock enforcement point defined |
| 13 | Account hierarchy **tree** UI; `InfluenceLevel` (High/Med/Low), `Sentiment` (Pos/Neutral/Unfav), team roles (AccountOwner, PresalesArchitect, ExecutiveSponsor, CustomerSuccess), `BuyingRole` incl. `EndUser` | ⚠️ "role enum", "influence notes" | Full enums restored in 16a |
| 14 | `CustomerDuplicateCheckService` + duplicate check at Customer create | ❌ | 17b |
| 15 | Merge permissions (`Account:Merge`, `Contact:Merge`, `Customer:Merge`) seeded + tenant backfill | ❌ | 17a/17b |
| 16 | Merge preserves `WriteProvenance`; `Status=Merged` + `MergedIntoId` | ⚠️ | Explicit + tests |
| 17 | Routing criteria: Country/GCC jurisdiction, Industry, AccountSegment, PostalPrefix, PriorityOrder, AssignedUserId | ⚠️ Specs say "region/industry/product family" | Restored; plus Lead-field gap flagged (Decision 11) |
| 18 | SLA thresholds config; breach notification via `SdrNotificationService` (a Campaign service) | ⚠️ | CRM job emits `LeadSlaBreached` event → Campaign consumer (no CRM→Campaign ref) |
| 19 | RLS + migration for `TerritoryAssignmentRule` | ⚠️ generic only | Explicit |
| 20 | 19a/19b: join-based RLS + DataSecurity tests for lines/splits/schedule/competitors | ❌ Specs omit RLS | Restored |
| 21 | `decimal(18,4)` + per-currency scale; **BHD/AED precision tests** on lines | ⚠️ | Restored |
| 22 | Revenue schedule recognition frequency (monthly/quarterly) | ⚠️ | Restored |
| 23 | Rule: Opportunity value = rollup of lines (or explicit override) | ❌ | 19a rule defined |
| 24 | Splits must be 100% **before commission/forecast attribution** | ❌ (hook missing) | Decision 7 + hooks in 21c/23 |
| 25 | `OpportunityChecklistCompletion` persistence + `RequirementLevel` (Mandatory/Recommended) — needed even for static item definitions | ❌ | SLS-20 |
| 26 | `StageHealth` enum (OnTrack/Slow/Stalled) + thresholds; `PipelineBoard.razor` badges | ⚠️ | SLS-20 (use existing `OpportunityStageHistory` for `StageEnteredAt`) |
| 27 | `SubmitForecast`, `AdjustForecast`, **`LockForecastPeriod`** commands; `QuotaAttainmentPercent` | ❌ Specs omit Submit/Lock | 21b/21c |
| 28 | Forecast categories Pipeline/BestCase/Committed/ClosedWon — needs a category source | ❌ (undefined) | Decision 8 |
| 29 | Forecast perms: Quota:Manage, Forecast:Read/Submit/Adjust (+Lock) | ⚠️ "etc." | Listed in §4 |
| 30 | Contract: `ContractType` (Quantity/Value), Incoterms, PaymentTerms, `TaxSnapshot`, `ExchangeRate`, Customer TRN, status **Terminated** | ⚠️ Specs say "Cancelled"; fields missing | Restored; `Terminate` command added |
| 31 | `CreateOrderFromContractCommand` (how an order links to a contract) | ❌ Specs omit | SLS-23 |
| 32 | Expiry alerts 30/60/90 via notification + `ActivityLog` | ⚠️ | SLS-23 |
| 33 | Activity: Appointment (start/end), `CallOutcome`, polymorphic types; timeline embedded in Customer/Quote/Order/Contract workspaces; sync = **metadata only** | ⚠️ | SLS-24 |
| 34 | Call list: **atomic SQL conditional lease** (Rule 5.57), 15-min TTL, outcomes (Connected/Voicemail/CallbackScheduled/NotInterested/Qualified) | ❌ Specs say rowversion/concurrency token — contradicts Rule 5.57 | SLS-25 corrected |
| 35 | `LogCallOutcomeCommand`, `ConvertCallParticipantCommand` (1-click Opportunity / Draft Quote) | ❌ Specs omit | SLS-25 |
| 36 | CallList bounded context (Campaign vs Sales vs ActivityLog — docs disagree) | ⚠️ | **Locked: CampaignManagement** (ADR-028; participants come from `CampaignSegment`) |
| 37 | SLS-26 full spec (templates, question types, route, visit, privacy) | ⚠️ deferred, spec lost | Retained in Appendix A |
| 38 | SLS-27: factors (StageHealth, buying-center coverage, activity recency, campaign engagement, quote validity, expiring contracts), 3 tools, `crm_score_lead` | ⚠️ | Restored; extends existing scorers |
| 39 | SLS-27 exit: `ToolCatalogSyncTests`, **`WriteToolsMustHavePendingActionTests`**, **golden-set on Ollama qwen3.5:9b** | ⚠️ | Restored |
| 40 | Scoring reads CRM + Sales + Campaign data → ADR-004 | ❌ unaddressed | Api-layer composer (Rule 5.61 proposal) |
| 41 | Docs: `UBIQUITOUS_LANGUAGE.md`, **`CONTEXT_MAP.md`**, `DECISION_LOG.md`, remove TODOs | ⚠️ CONTEXT_MAP dropped | Per-session closeout checklist + §9 glossary |
| 42 | Ready-to-paste session primers | ❌ dropped entirely | §8 |
| 43 | Per-session test lists | ⚠️ | Each session has Tests |
| 44 | Specs 15B-1 says *"EF.Property value-object pattern, not `EF.Property<Guid>` on VOs"* | ❌ **wrong — inverts rules 5.11/5.22** | Corrected (§2) |
| 45 | ADR-025–029, Rules 5.54–5.60, 10-point DoD, paths, permission style, enum converters, outbox, nullable-then-backfill | ✅ | Carried |

---

## 2. Contradictions found in the reconciled documents (all fixed here)

1. **EF identity comparison:** Specs 15B-1 tells the implementer *not* to use `EF.Property<Guid>`. Correct rule (5.11/5.22 + project memory): `EF.Property<Guid>(x,"Id") == vo.Value`; never VO record equality, never `EF.Property<VOType>`.
2. **Call-list locking:** Specs use rowversion; Rule 5.57 requires one atomic SQL conditional update (`WHERE LockedByUserId IS NULL OR LockExpiresAt < SYSUTCDATETIME()`).
3. **Contract status:** Specs `Cancelled` vs ADR-026 `Terminated`. → `Draft, Active, Expired, Terminated`.
4. **CallList context:** three different answers. → CampaignManagement.
5. **Commercial blocks:** original put columns in 15B; Specs push them to 16b as "placeholders" (guaranteeing a second migration on `Customers`). → columns in 15B-1, enforcement in 16b.
6. **SLS-20 static option** lists only item definitions; completion state still needs a table.
7. **SLS-21a** references "FC-3/FC-4" — IDs not verifiable from any supplied document; treat as "Track 8 forecast work" and confirm in Wave 0.
8. **Decision defaults:** Updated plan gives defaults for 1, 3, 5, 6 only. v3.0 proposes defaults for all (§7).

---

## 3. Architecture constraints (ADR-025 → 029, restated precisely)

| ADR | Decision (v3.0 wording) |
|---|---|
| **025** Golden-record merge | Loser: `Status=Merged`, `MergedIntoId=winner`, `WriteProvenance` preserved; no hard delete. `AccountMerged/ContactMerged/CustomerMerged` published via outbox **after** `SaveChanges`; consumers re-parent children idempotently. |
| **026** SalesContract | In SalesManagement, bound to `CustomerId` only. `DocumentType.SalesContract`. Call-offs = append-only `ContractCallOffEntry`; reject over-draw and orders outside `[StartDate,EndDate]`. RLS direct + join-based; owned-collection reads via two-step raw SQL. |
| **027** Quota & forecast | `SalesQuotaPlan`, `QuotaAllocation`, `SalesForecast`, `ForecastAdjustment` in SalesManagement; period model per Decision 2; source = Track 8 event-fed `SalesPipelineEntry` + reconcile (Decision 5); immutable adjustments; period locks. |
| **028** Call lists & AI scoring | `CallList/CallListParticipant` in **CampaignManagement**, atomic SQL lease, 15-min default TTL. Scoring/NBA = deterministic read-only queries exposed via MCP, `AgentReportPolicy` redaction (no `UnitCost`/`MarginPercent`). |
| **029** Sales Customer master | Customer aggregate in SalesManagement; standalone create allowed; Quote = `CustomerId` **or** CRM account + snapshot; SalesOrder/Contract require Customer (domain for new writes, DB nullable until backfill verified); promotion at Quote→Order; blocks + credit enforced on `Quote.Issue` (when Customer set) and `SalesOrder.Confirm`. |

**Cross-context reads (new, Rule 5.61 proposal):** any feature needing data from ≥2 bounded contexts (scoring, global search, NBA) composes at the **Api layer** via `IMediator` fan-out (precedent: `GlobalSearchComposer`), never via a cross-context EF join or a project reference. Sequential awaits (no `Task.WhenAll` on one DbContext).

**Architecture tests to add (target ≥ 14):** `SalesManagement_must_not_reference_CustomerRelationship`; `CustomerRelationship_must_not_reference_SalesManagement`; `CampaignManagement_must_not_reference_SalesManagement/CRM`; all new `ICommand`s carry `[Permission]`; new domain events are `sealed record` with `OccurredAt`.

---

## 4. Rules 5.54–5.60 (+5.61 proposed) and shared catalogues

| Rule | Meaning |
|---|---|
| 5.54 | SalesOrder/SalesContract bind to Sales `CustomerId`; Quote may use Customer or CRM+snapshot; conversion promotes Customer + outbox. |
| 5.55 | Idempotent promotion (filtered unique `(TenantId, SourceCrmAccountId)`); merges mark Merged and re-parent via events. |
| 5.56 | Revenue splits = 100.00 %; call-offs append-only; reject over-consumption. |
| 5.57 | Call-list claim = single atomic SQL conditional update. |
| 5.58 | Geo captured only on explicit user action; survey PII under retention policy + RLS (UAE/KSA PDPL). |
| 5.59 | Scores = deterministic weighted rules + `ScoreFactorDto` breakdown; never LLM-generated numbers. |
| 5.60 | Order/Delivery/Billing blocks + credit live on Sales Customer; enforced on `Quote.Issue` (Customer set) and `SalesOrder.Confirm`. |
| 5.61 (proposed) | Multi-context reads compose in the Api layer; no cross-context joins/references. |

Align numbering with `DECISION_LOG` first (v14/v16 numbering differs from the v2.1 citations: 5.5 = repo naming; non-empty migration = 5.9/5.13; raw SQL = 5.33/5.35–5.37).

**New permissions (seed in `SystemRoleSeeder` + idempotent tenant backfill):**
`Customer:Read|Create|Manage|Merge` · `Account:Merge` · `Contact:Merge` · `TerritoryRule:Manage` · `Opportunity:ManageLines` (confirm vs existing) · `Quota:Manage` · `Forecast:Read|Submit|Adjust|Lock` · `Contract:Read|Create|Manage|Terminate` · `CallList:Manage|Work` · (SLS-26 if built) `Survey:Manage|Respond`, `FieldVisit:Manage|Execute`.

**New events (all `sealed record`, `OccurredAt`, primitives only, `ITenantScopedMessage`):**
`CustomerCreatedFromCrmAccount` (Sales→CRM) · `AccountMerged` / `ContactMerged` (exist — audit) · `CustomerMerged` · `LeadTerritoryAssigned` · `LeadSlaBreached` · `ContractCallOffRecorded` / `ContractCallOffReleased` · `ContractExpiring` · `ForecastPeriodLocked` · `CallParticipantConverted`.

**Migrations (open every `Up()`; apply Model, Pool, IesStrategy, and any existing Isolated tenant DBs):**
`AddSalesCustomerMaster` · `AddCustomerToQuoteAndOrder` (+ nullable `Quote.AccountId` if needed) · `AddAccountConvertedCustomerId` (CRM) · `AddAccountHierarchyAndBuyingCenter` (CRM) · `AddCustomerHierarchyAndBlocks` (Sales) · `AddTerritoryAssignmentRules` (Sales) + `AddLeadRoutingFields` (CRM) · `AddOpportunityLinesSplitsSchedule` · `AddCompetitors` · `AddStageChecklists` · `AddExchangeRatesStageProbabilityFiscalPeriods` · `AddQuotasAndForecasts` · `AddSalesContracts` · `AddContractLinkToSalesOrder` · `AddActivityRelatedTypesAndSync` (ActivityLog) · `AddOutboundCallLists` (Campaign).

---

## 5. Wave 0 — SLS-15A (gate; blocks everything)

1. Confirm `feature/sls-quote-to-cash` merged; `Quote.cs` intact (restored copy is source of truth); `AiToolRegistry` local residual applied.
2. `dotnet build` full solution **including Web**; architecture 11/11; `DataSecurity.Tests`; `graphify update .`.
3. **Sales outbox:** verify or build `SalesOutboxDispatcher` + publisher worker (shape of `CampaignOutboxDispatcher`; MassTransit EF outbox fails with tenant-resolved connections). Prove one test event published. Write the sentence: *"Sales publishes domain events via ___."*
4. Confirm `IIdempotentCommand`, `WriteProvenance`, `ITenantScopedMessage`/`TenantContextConsumeFilter` usable from Sales.
5. **Hub inventory** (public surface snapshot): `Quote.cs`, `SalesOrder.cs`, `SalesOrderFromAcceptedQuoteCreator`, `CreateSalesOrderCommand`, approve-quote handler, Sales repositories, `GlobalSearchComposer`, `ApiClient*`, `Opportunity.cs`.
6. **Decoupling audit (new):** list every Sales file that reads `crm.*`/`AccountId` names (report handlers e.g. `SalesQuoteRegisterHandler`, dashboard/composers, public-quote page, PDF). Output = list for 15B-3.
7. **Quote shape check (new):** does Quote already carry buyer snapshot fields? Is `AccountId`/`ContactId` nullable?
8. Read `Account.cs` — confirm `ConvertToCustomer()` / `AccountConvertedToCustomer` semantics (default: reuse, see 15B-2).
9. RLS status of `activitylog`, `aiorch` (known TD-2/TD-3 gaps); `IActivityRepository.GetOpenTasksForUserAsync` drift.
10. N5: EnterpriseStructure migration-history table name; `DocumentNumberingConfig` fallback for new `DocumentType`s (`Customer`, `SalesContract`) on existing tenants.
11. Commit cleaned ADR-025–029 (strip "Use code with caution", fix diagram), DECISION_LOG entries, UBIQUITOUS_LANGUAGE (§9).

**Exit:** green build/tests; outbox path documented; hub list + decoupling list attached to closeout. **No 15B-1 before this.**

