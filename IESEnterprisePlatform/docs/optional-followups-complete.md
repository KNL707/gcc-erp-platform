# Optional follow-ups (2026-12-05)

## Done on main

| Item | Notes |
|------|--------|
| Token usage | `AiCompletionResult.TokenUsage`; Ollama `prompt_eval_count`/`eval_count`; Claude `usage`; `AiCallTokenContext` → Composite telemetry |
| Feedback API | `POST /api/ai/telemetry/{telemetryId}/feedback?tenantId=` body `{ feedback, notes }` |
| P2-03 | `WorkflowStepIdResolver` already in consumer |
| Activity executor | Local consumer patch: activity_* tools + `createdByUserId = run.RequestedByUserId` (apply from artifacts if not merged) |

## Wire-up (Api Program.cs)

```csharp
app.MapAiTelemetryFeedbackEndpoints();
```

Also ensure `AiProviderFallbackChain` sets `AiCallTokenContext.Current = result.TokenUsage` around `auditSink.RecordAsync` on success (if not already on your branch).

## Still optional product work

1. **List-Unsubscribe** header on outbound campaign MIME pointing at existing unsubscribe endpoint.
2. **WhatsApp → AI**: when a feature reads inbound WA text, `FenceAsUserContent(body, "WhatsAppInbound")` + optional `Scan`.
3. **Fit-score UI**: pass `telemetryId` into Accept/Reject and call feedback API.
