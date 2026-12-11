# AI Provenance — Sprint 1 Implementation (Platform Spine)

**Date:** 2026-12-11  
**Branch:** `feature/ai-provenance-sprint1` (from `CommercialAgents-P6-Step1`)  
**Repo:** `KNL707/gcc-erp-platform`  
**Plan:** `AI_PROVENANCE_TRACKING_PLAN_v2.md`  
**Scope:** Platform spine only — **no entity columns** (Lead/Quote/etc.)

## Locked decisions

| ID | Decision |
|---|---|
| D3 | Stamp `X-Ai-*` on **McpApiClient**, only when caller passes WriteProvenance |
| D6 | Register **only** ProvenanceAuditBehaviour via `cfg.AddOpenBehavior` |
| Telemetry | Add nullable AiCorrelationId on AiTelemetryEvent |
| Atomicity | Best-effort after domain success; log sink failures |
| Idempotency | Unique filtered index (TenantId, AiCorrelationId, EntityType, EntityId, Action) WHERE AiCorrelationId IS NOT NULL |
| R-P1 | Accept forgeable headers; reports labelled attributed |
| Existing AI audit | Keep call-level AiAssist rows; new rows use ChangeOrigin |
| G-PIPE | Separate security issue — do not enable AuthorisationBehaviour |

## Files on this branch

### Platform (SharedKernel)
- `src/Platform/.../Provenance/WriteProvenance.cs`
- `IWriteProvenanceAccessor.cs`, `WriteProvenanceAccessor.cs`
- `IProvenanceAuditSink.cs`

### AuditLog
- `AuditEntry.cs` — provenance columns
- `AuditEntryConfiguration.cs` — indexes + UX_AuditEntries_Provenance
- `RecordAuditEntryCommand.cs` — optional trailing provenance params
- `Infrastructure/Provenance/AuditLogProvenanceAuditSink.cs`
- Migration `20261211230000_AddAuditEntryProvenanceColumns.cs` (verify Up() then apply)

### Api
- `Behaviours/ProvenanceAuditBehaviour.cs`
- `Middleware/WriteProvenanceMiddleware.cs`

### Docs (apply manually)
- `Sprint1-Program.Api.PROVENANCE.wireup.txt`
- `Sprint1-McpApiClient.PROVENANCE.patch.cs`
- `Sprint1-AiAssistOrchestrator.PROVENANCE.patch.cs`
- `Sprint1-AiTelemetryEvent.PROVENANCE.cs`

### Tests
- `tests/.../Provenance/ProvenanceIdempotentAuditTests.cs`

## Apply remaining wire-up

1. Program.cs: register accessor, sink, AddOpenBehavior, UseWriteProvenance (see wireup txt)
2. McpApiClient: stamp headers when provenance passed (see patch)
3. Orchestrator: mint correlation on confirm (see patch)
4. Generate EF migration properly if the sketch needs Designer/Snapshot updates
5. Do not enable AuthorisationBehaviour in this PR
