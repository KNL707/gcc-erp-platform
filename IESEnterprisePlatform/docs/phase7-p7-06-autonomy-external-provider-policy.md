# P7-06 — Autonomy + external AI providers (decision record)

**Status:** Accepted  
**Branch:** `CommercialAgents-P6-Step1`  
**Related:** P7-01 autonomy opt-in, P1-10 untrusted content, P3 telemetry

## Decision

When **AutonomyEnabled** is true for a tenant, background recompute may call the tenant’s configured AI provider (including **external** cloud models if selected). That is allowed only under the constraints below.

## Constraints (must hold)

1. **Opt-in only**  
   - `AutonomyEnabled` defaults **false** (EF + migration).  
   - Each action must appear in `AutonomyAllowedActions` (`AiAutonomyActions` closed set).

2. **No autonomous writes to CRM/Sales**  
   - Allow-list is recompute/suggest into **AiFieldValue** only (`recompute.*`, `enrich.*`).  
   - Architecture test forbids overlap with `McpToolCatalog.WriteToolNames`.

3. **System actor**  
   - Background work uses `AiSystemActor` (never `Guid.Empty`).

4. **Redaction / data minimization before external providers**  
   When the effective provider is **not** a local-only endpoint (e.g. not Ollama on loopback):

   | Send | Do not send |
   |------|-------------|
   | Structured scores, stage enums, factor codes | Free-text opportunity titles/notes as model *instructions* |
   | P1-10 wrapped inbound text only inside UNTRUSTED markers | Raw secrets, tokens, connection strings |
   | Tenant/business unit ids needed for audit | Full account dumps, attachment binaries |

   Opportunity health narration already uses **structured factors only** (no title/notes in the prompt). Lead fit prompts must keep untrusted blocks marked. New autonomous features must follow the same pattern.

5. **Kill switches**  
   - `AiEnabled = false` stops all AI (chat + autonomy).  
   - `AutonomyEnabled = false` stops background only.

6. **Telemetry**  
   - Autonomous calls still go through the audit/telemetry sinks (model id, feature key, actor kind = System).

## Non-goals (v1)

- Multi-node shared debounce store  
- Autonomous tool execution (write tools)  
- Automatic enablement for any tier

## Review triggers

Revisit this ADR if:

- A new `AiAutonomyActions` key is proposed that is not `recompute.*` / `enrich.*`  
- External providers will receive additional PII fields  
- Autonomy is enabled by default for a product tier

## References

- `AiAutonomyActions`, `TenantAiSettings.AllowsAutonomy`  
- `LeadFitScoreEnrichmentConsumer`, `OpportunityHealthEnrichmentConsumer`  
- Migration `20261208180000_AddTenantAutonomyConfig` (`AutonomyEnabled` default **false**)
