# CAM-BUDGET-0 — Campaign Budget & Spend Foundations

**Status:** FROZEN  
**Date:** 2026-10-03  
**Branch:** `feature/cam-budget-0-foundations`  
**Context:** `IESEnterprise.CampaignManagement`

This document freezes the vocabulary and architectural decisions for turning the existing informational `CampaignBudget` VO into full campaign budget + spend management. Downstream phases (domain, API, reporting, UI) must conform to these decisions.

---

## Current state (baseline)

- `CampaignBudget` (Amount + Currency) exists on both `SingleSendCampaign` and `WorkflowCampaign`.
- It is **informational only** — no behavioural enforcement (explicit comment in domain).
- Set at creation time (Workflow fully wired; Single-send handler supports it but public create DTO is incomplete).
- Surfaced in `campaign.performance` report and a dashboard KPI.
- No actual/committed spend, no remaining budget, no limits, no audit of changes.

---

## Frozen decisions

| # | Decision | Value |
|---|----------|-------|
| D1 | Planned budget location | Remains the existing nullable `CampaignBudget?` on the campaign aggregate |
| D2 | Spend model | Separate entity/collection `CampaignSpendItem` linked by CampaignId (not embedded owned collection for query flexibility) |
| D3 | Spend classification | `SpendCategory` + `SpendType` enums (see Domain/ValueObjects/CampaignEnums.cs) |
| D4 | Currency policy (v1) | Single currency per campaign; spend lines must match campaign budget currency; no FX conversion |
| D5 | Budget mutability | Allowed while campaign is Draft (SingleSend also Scheduled); blocked after Sent / Active / Completed |
| D6 | Soft limit | Default 80 % of Planned (Actual + Committed). Warning / notification only |
| D7 | Hard limit | Feature-flagged (`CampaignBudget.HardLimitEnabled`). When on, blocks send/activate if Actual + Committed ≥ Planned |
| D8 | Cross-context | No runtime joins to Finance/AP. Spend is captured inside CampaignManagement. Future PO matching is out of scope for this wave |
| D9 | ADR-004 | CampaignManagement never reads CRM or Finance DbContexts for budget/spend |
| D10 | BU scope | All spend and budget operations respect effectiveBusinessUnitIds (same as existing campaign queries) |
| D11 | Money representation | Continue using `CampaignBudget` / Amount+Currency pattern; no new shared Money VO required for v1 |
| D12 | Time-phased budgets | Out of scope for this wave |
| D13 | Shared budgets across campaigns | Out of scope for this wave |

---

## New domain vocabulary (Phase 0)

```csharp
public enum SpendCategory
{
    Media = 1,
    Creative = 2,
    Agency = 3,
    Tools = 4,
    Events = 5,
    Other = 6
}

public enum SpendType
{
    Planned = 1,    // forecast line item
    Committed = 2,  // purchase order / reservation
    Actual = 3      // invoiced / paid
}
```

`CampaignBudget` itself is unchanged. Future methods `SetBudget` / `ClearBudget` will be added on the aggregates in Phase 1.

---

## Target summary shape (consumed by API & reporting)

```
PlannedAmount
CommittedAmount
ActualAmount
RemainingAmount          = Planned - (Actual + Committed)   // can be negative
UtilizationPct           = (Actual + Committed) / Planned * 100
SoftLimitExceeded        = UtilizationPct >= 80
HardLimitExceeded        = UtilizationPct >= 100   // only meaningful when flag on
Currency
```

---

## Phase map (reference)

| Phase | Scope |
|-------|--------|
| **0** | Foundations + this freeze (this document + enums) |
| **1** | Domain model, `CampaignSpendItem`, migration, `SetBudget`/`ClearBudget` |
| **2** | Commands / queries / summary service |
| **3** | API endpoints |
| **4** | Reporting (`campaign.performance` extension + `campaign.budget-utilization`) |
| **5** | Web UI (budget card, spend table, progress) |
| **6** | Hard-limit flag, soft alerts, audit, tests |

---

## Out of scope (explicit)

- Multi-currency / FX rates
- Time-phased / monthly budget distribution
- Shared budget pools across campaigns
- Full Finance/AP integration or automatic PO matching
- Cost-per-lead / ROI that requires new CRM cross-context joins at query time
- AI budget recommendations

---

## Compatibility

- Existing `BudgetAmount` / `BudgetCurrency` columns remain.
- Existing campaigns with or without a budget continue to work unchanged.
- New spend table is additive; no backfill required for Phase 1.

Any change to the decisions above requires an explicit amendment to this document before Phase 1 implementation proceeds.
