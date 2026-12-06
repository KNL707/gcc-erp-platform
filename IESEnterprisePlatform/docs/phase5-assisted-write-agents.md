# Phase 5: Assisted write agents

**Plan source:** IES_AI_Agents_Review_and_Plan.md  
**Active branch:** `p5-04-05-06` (from main)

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
| P5-01 | `BuildPendingAction` for `crm_advance_opportunity_stage` + `crm_create_lead` | **Done on main** |
| P5-02 | Architecture test: write tools need pending action or allow-list | **Done on main** |
| P5-03 | Approver ≠ requester on workflow | **Done** in domain `Approve()` |
| P5-04 | Attachment upload by reference id | **In progress** — store + stage API + by-ref endpoint on `p5-04-05-06`; registry/catalog/DI local wire-up required (see `docs/phase5-p5-04-05-06.md`) |
| P5-05 | Dedup suggestions before convert | **In progress** — `crm_find_duplicate_candidates` tool added; register in catalog/registry + enhance convert pending action |
| P5-06 | Qualification accept UX polish | **In progress** — `AiFitScoreAcceptCard` polish on branch; bind `CurrentReadinessScore` / `OnAcceptedScore` in LeadQualify |

## P5-01 acceptance

1. Stage advance shows confirmation dialog before invoke.
2. Create lead shows confirmation dialog before invoke.
3. P5-02 tests green after registry updates.
4. Catalog-sync tests remain green.

## Next local steps (required to finish branch)

1. `git fetch && git checkout p5-04-05-06`
2. DI + `MapAiStagedFileEndpoints` + `MapCrmAttachmentByRefEndpoints` in Api `Program.cs`
3. Wire `UploadOpportunityAttachmentByRefHandler` to real domain upload (do not leave NotImplemented)
4. Catalog/registry: `fileReferenceId` instead of `fileDataBase64`; add `crm_find_duplicate_candidates`
5. Remove upload from P5-02 allow-list after `buildPendingAction` is added
6. LeadQualify: pass readiness + OnAcceptedScore into AiFitScoreAcceptCard; drop duplicate inline accept if card is primary
