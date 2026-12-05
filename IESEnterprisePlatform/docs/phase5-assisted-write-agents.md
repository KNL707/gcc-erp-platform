# Phase 5: Assisted write agents

**Plan source:** IES_AI_Agents_Review_and_Plan.md

## Scope

Lead Qualification (suggest → human applies), Convert/Dedup, and Stage Advancement — all through **human-confirmed** commands.

| Channel | Mechanism |
|---------|-----------|
| Chat | `IAiWriteConfirmationService` / `AiActionConfirmDialog` via `BuildPendingAction` |
| Workflow | Phase 1 approval + **approver ≠ requester** (already in `AiWorkflowRun.Approve`) |
| Attachments | Reference-based IDs (P5-04), not base64 through the model |

## Work items

| ID | Item | Status |
|----|------|--------|
| P5-01 | `BuildPendingAction` for `crm_advance_opportunity_stage` + `crm_create_lead` | Local paste (artifacts/P5-01-PendingActions.cs.txt) |
| P5-02 | Architecture test: write tools need pending action or allow-list | Test on main |
| P5-03 | Approver ≠ requester on workflow | **Done** in domain `Approve()` |
| P5-04 | Attachment upload by reference id | Design only |
| P5-05 | Dedup suggestions before convert | Not started |
| P5-06 | Qualification accept UX polish | Not started |

## P5-01 acceptance

1. Stage advance shows confirmation dialog before invoke.
2. Create lead shows confirmation dialog before invoke.
3. P5-02 tests green after registry updates.
4. Catalog-sync tests remain green.
