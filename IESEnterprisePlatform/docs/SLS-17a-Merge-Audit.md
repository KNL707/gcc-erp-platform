# SLS-17a — CRM Merge Audit + Weighted Scoring

**Branch:** `feature/sls-15b-customer-master`  
**HEAD at audit:** `401d569` (DuplicateScoring from SLS-17a)  
**Date:** 2026-12-20

## Existing merge handlers

### Account merge (`MergeAccountsCommand`)
| Related entity | Re-parented in handler? | Mechanism |
|----------------|-------------------------|-----------|
| Contact | **Yes** | `contact.ReassignAccount(survivor)` + publish `ContactReassigned` |
| Lead | **Yes** | `lead.ReassignAccount(survivor)` |
| Opportunity | **Yes** | `opportunity.ReassignAccount(survivor)` |
| Activity | **No** | `AccountMerged` published; **no ActivityLog consumer found** on branch |
| Campaign enrollment | **No** | No consumer / no in-handler update |
| Quote (`AccountId`) | **No** (gap-fixed this session) | `AccountMergedSalesConsumer` re-points Sales |
| SalesOrder (`AccountId`) | **No** (gap-fixed this session) | Same consumer |
| Sales Customer | Deferred | SLS-17b Customer merge |

### Contact merge (`MergeContactsCommand`)
| Related entity | Re-parented? |
|----------------|--------------|
| Lead | **Yes** |
| Opportunity | **Yes** |
| Activity | **No** (`ContactMerged` published; no ActivityLog consumer) |
| Quote / SalesOrder ContactId | **No** |

## Events
- `AccountMerged(LoserAccountId, TenantId, SurvivorAccountId, SurvivorAccountName, OccurredAt)` : `ITenantScopedMessage`
- `ContactMerged(...)` : `ITenantScopedMessage`

## Duplicate scoring
- Present: `Application/Duplicates/DuplicateScoring.cs` + unit tests (`401d569`)
- Gap-fixed: ranked queries `FindRankedDuplicateAccountsQuery` / `FindRankedDuplicateContactsQuery` call `DuplicateScorer`
- Legacy exact-match `FindDuplicateAccountsQuery` / `FindDuplicateContactsQuery` retained

## Exit
- This audit document on branch
- Ranked scoring API returns confidence-ordered matches
- Account merge re-points Quote/Order AccountId via Sales consumer
