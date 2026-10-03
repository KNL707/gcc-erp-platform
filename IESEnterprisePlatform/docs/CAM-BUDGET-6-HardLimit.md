# CAM-BUDGET-6 — Hard budget limit

**Status:** Implemented  
**Date:** 2026-10-03  
**Implements:** D7 from CAM-BUDGET-0-Foundations.md

## Config

```json
{
  "CampaignBudget": {
    "HardLimitEnabled": false,
    "SoftLimitPercent": 80
  }
}
```

Place in Api `appsettings.json` / `appsettings.Development.json` or environment:

```
CampaignBudget__HardLimitEnabled=true
```

Default is **false** (UI warnings only; lifecycle and spend not blocked).

## Behaviour when `HardLimitEnabled=true`

| Action | Effect |
|--------|--------|
| Add Committed / Actual spend that would make Actual+Committed ≥ Planned | **Blocked** (`CampaignDomainException`) |
| Update spend increasing counted amount past Planned | **Blocked** |
| Planned spend lines | **Not counted** — no hard block |
| Committed → Actual conversion | **Allowed** (total unchanged) |
| Mark single-send **Sent** | **Blocked** if already over/at plan |
| **Activate** workflow | **Blocked** if already over/at plan |

Soft limit (80%) remains warning-only in the UI regardless of the flag.

## Components

- `CampaignBudgetOptions` — configuration binding
- `ICampaignBudgetLimitService` / `CampaignBudgetLimitService`
- `CampaignBudgetHardLimitBehavior<,>` — MediatR pipeline for send/activate
- Spend handlers call `EnsureWithinHardLimitAsync` for Committed/Actual
