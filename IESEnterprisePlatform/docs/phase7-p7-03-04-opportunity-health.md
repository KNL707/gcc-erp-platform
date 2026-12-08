# P7 — Opportunity health consumer + debounce + default test

## OpportunityHealthEnrichmentConsumer

- Events: `OpportunityCreated`, `OpportunityStageAdvanced`, `OpportunityStatusChanged`
- Gate: `AllowsAutonomy(recompute.opportunity_health)`
- Actor: `AiSystemActor`
- Writes `AiFieldValue` key `opportunity_health` only (no Opportunity mutation)
- Score: `OpportunityHealthScorer` (deterministic); narration optional via `OpportunityHealthNarrationFeature`

## P7-04 Debounce

`AiAutonomyDebounce.TryAcquire(key)` — 60s default window, process-local.

Applied on opportunity health. Apply the same key pattern on `LeadFitScoreEnrichmentConsumer`:

```csharp
var debounceKey = $"{tenantId:N}:lead-fit:{leadId:N}";
if (!AiAutonomyDebounce.TryAcquire(debounceKey)) return;
```

## Architecture test

`AutonomyDefaultsArchitectureTests` — AutonomyEnabled defaults false; allow-list required.

## Register (required locally if not auto-discovered)

**CustomerRelationshipExtensions.cs** after LeadFit lines:

```csharp
services.AddScoped<OpportunityHealthNarrationFeature>();
services.AddScoped<OpportunityHealthEnrichmentConsumer>();
```

**Program.cs** MassTransit:

```csharp
x.AddConsumer<OpportunityHealthEnrichmentConsumer>();
```

## Enable for a tenant

PUT `/api/ai/settings`:

```json
{
  "aiEnabled": true,
  "autonomyEnabled": true,
  "autonomyAllowedActions": ["recompute.opportunity_health"]
}
```
