# Phase 3 — AI quality, telemetry, prompt injection (P3-03 / P3-04 / P3-05)

## Status (2026-12-05)

| ID | Item | Status |
|----|------|--------|
| **P3-03** | Golden sets per AI feature | **Done** — offline fixture tests (no live model in CI) |
| **P3-04** | AI telemetry table | **Code done** — entity/config/sink/composite DI; **apply migration locally if table missing** |
| **P3-05** | Prompt-injection suite | **Done** — guard + tests; fit-score fences free-text fields |

## P3-03 Golden sets — model decision

**CI / default:** golden tests are **offline**. They validate that production parsers accept the expected JSON *shapes* stored under `tests/.../AiQuality/Golden/`. They do **not** call Ollama or Claude.

**When to re-run:** after every system-prompt change or parser change for `lead.fit_score` / `ai_orchestration.goal_to_workflow`.

**Live model (optional, not CI):** if you want empirical checks against the local 9B stack, run a manual notebook or a `[Trait("LiveModel","true")]` test filtered out of CI, targeting:

- Model: `Ai:Ollama:Model` / legacy `Ai:OllamaModel` (default `qwen3.5:9b`)
- Base URL: `Ai:Ollama:BaseUrl` (default `http://localhost:11434`)

Do **not** bind golden *assertions* to a live model’s free-form text — only shapes and allowlists stay in CI goldens.

```powershell
dotnet test tests/IESEnterprise.Architecture.Tests --filter "FullyQualifiedName~AiQuality"
```

## P3-04 Telemetry

**Columns:** FeatureKey, Provider, Model, tokens, LatencyMs, Succeeded, Error, Feedback, TenantId, BU, UserId, OccurredAtUtc.

**Code:** `AiTelemetryEvent`, EF config, `DbSet`, `IAiTelemetrySink` / `EfAiTelemetrySink` / `NullAiTelemetrySink`, `CompositeAiCallAuditSink` (framework).

**DI:** `AddAiOrchestration` registers `IAiTelemetrySink` → `EfAiTelemetrySink`. CRM registers:

```csharp
services.AddScoped<ApiSideAiCallAuditSink>();
services.AddScoped<IAiCallAuditSink>(sp =>
    new CompositeAiCallAuditSink(
        sp.GetRequiredService<ApiSideAiCallAuditSink>(),
        sp.GetService<IAiTelemetrySink>() ?? new NullAiTelemetrySink()));
```

### Local migration (if `aiorch.AiTelemetryEvents` not present)

```powershell
cd IESEnterprisePlatform
dotnet ef migrations add AddAiTelemetryEvents `
  --project src/AiOrchestration/IESEnterprise.AiOrchestration `
  --startup-project src/Presentation/IESEnterprise.Api `
  --context AiOrchestrationDbContext

dotnet ef database update --context AiOrchestrationDbContext `
  --project src/AiOrchestration/IESEnterprise.AiOrchestration `
  --startup-project src/Presentation/IESEnterprise.Api
```

### Follow-ups (optional)
1. Populate token counts from Ollama/Claude usage fields.
2. Return `telemetryId` on fit-score API and call `RecordFeedbackAsync` from Accept/Edit/Reject UI.

## P3-05 Prompt injection

`AiUntrustedTextGuard.Scan` + `FenceAsUserContent`.
Tests: `AiUntrustedTextGuardTests` (same AiQuality filter as goldens).

Lead fit-score free-text (`Description` when present) is fenced before prompt assembly.
