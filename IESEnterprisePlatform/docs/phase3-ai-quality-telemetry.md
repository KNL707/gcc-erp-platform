# Phase 3 — AI quality, telemetry, prompt injection (P3-03 / P3-04 / P3-05)

## Status (2026-12-04)

| ID | Item | Status |
|----|------|--------|
| **P3-03** | Golden sets per AI feature | **Done** — `tests/.../AiQuality/Golden/*.json` + `AiGoldenSetTests` |
| **P3-04** | AI telemetry table | **Code done** — entity/config/sink; **migration apply local** |
| **P3-05** | Prompt-injection suite | **Done** — `AiUntrustedTextGuard` + `AiUntrustedTextGuardTests` |

## P3-03 Golden sets

Location: `tests/IESEnterprise.Architecture.Tests/AiQuality/Golden/`

- `lead.fit_score.json` — score bands + rationale tokens
- `ai_orchestration.goal_to_workflow.json` — steps shape + tool allowlist

Run on every **model** or **system-prompt** change (critical with a 9B local model):

```powershell
dotnet test tests/IESEnterprise.Architecture.Tests --filter "FullyQualifiedName~AiQuality"
```

Add a new golden file when you ship a new `FeatureKey`.

## P3-04 Telemetry table

**Columns:** FeatureKey, Provider, Model, Prompt/Completion/Total tokens, LatencyMs, Succeeded, Error, Feedback (None/Accepted/Edited/Rejected), FeedbackNotes, TenantId, BU, UserId, OccurredAtUtc.

**Code:**
- `AiTelemetryEvent` + EF config + `DbSet` on `AiOrchestrationDbContext`
- `IAiTelemetrySink` / `EfAiTelemetrySink` / `NullAiTelemetrySink`
- `CompositeAiCallAuditSink` (Api) — mirrors each audit call into telemetry

### Local migration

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

(Repeat per tenant aiorch schema if you use multi-DB tenancy.)

### Program.cs wire-up (one-time)

Replace direct `IAiCallAuditSink` → `AiCallAuditSink` with:

```csharp
builder.Services.AddScoped<AiCallAuditSink>();
builder.Services.AddScoped<IAiCallAuditSink>(sp =>
    new CompositeAiCallAuditSink(
        sp.GetRequiredService<AiCallAuditSink>(),
        sp.GetService<IAiTelemetrySink>() ?? new NullAiTelemetrySink()));
```

`AddAiOrchestration` already registers `IAiTelemetrySink` → `EfAiTelemetrySink`.

### Feedback (accept / edit / reject)

Call `IAiTelemetrySink.RecordFeedbackAsync(telemetryId, tenantId, AiUserFeedback.Accepted|Edited|Rejected, notes)` from accept-fit-score / reject UI when you have the correlation id. Optional: return `telemetryId` from AI feature responses later.

### Tokens

`AiTokenUsage` is on the framework contracts. Wire Ollama/Claude completion results to populate `PromptTokens`/`CompletionTokens` when the provider response includes usage; Composite sink currently writes null tokens until that is filled in providers.

## P3-05 Prompt injection

`AiUntrustedTextGuard.Scan(text)` flags classic injection patterns.
`FenceAsUserContent(text, sourceLabel)` wraps lead notes / WhatsApp bodies before prompt assembly.

**Recommended call sites (local):**
- Lead notes / description fed into any AI feature → fence + optionally refuse if `IsSuspicious`
- Inbound WhatsApp body before AI classification / reply → same

```csharp
var scan = AiUntrustedTextGuard.Scan(note);
var userBlock = AiUntrustedTextGuard.FenceAsUserContent(note, "LeadNote");
// include userBlock in the user message; log scan.MatchedRules if suspicious
```

## Still optional / follow-ups

1. Populate token counts from Ollama/Claude responses into telemetry.
2. Return `telemetryId` on fit-score API responses and record Accept/Edit/Reject from UI.
3. Live (optional) golden run against Ollama 9B behind a `[Trait("LiveModel","true")]` filter — not required for CI.
