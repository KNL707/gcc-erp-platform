// PATCH: AiAssistOrchestrator + AiToolRegistry
// On write confirm: mint CorrelationId (pending.Id or NewGuid),
// WriteProvenance.ForChat(...), pass into tools.InvokeAsync(..., provenance, ct)
// Registry threads provenance into McpApiClient write methods.
// No ambient accessor in Web (D5).
