# Ops: Counting AI transactions

## Headline KPI

```sql
SELECT COUNT(DISTINCT AiCorrelationId) AS AiTransactions
FROM audit.AuditEntries
WHERE ChangeOrigin = N'AiAgent'
  AND AiCorrelationId IS NOT NULL;
```

Optional date window: `AND OccurredAt >= @From AND OccurredAt < @To`.

## Do not count

- `ChangeOrigin = 'System'` with `ParentCorrelationId` (downstream) — not headline
- Telemetry-only events in `aiorch.AiTelemetryEvents`
- Failed / declined chat actions (no audit write)

## Surfaces

| Surface | Scope |
|---|---|
| `/ai/activity` | Current user only |
| `/ai/audit-explorer` | Permission-gated (`Report:Ops.AuditActivity` / Admin) |
| Report `ops.ai-agent-activity` | Same permission; **never** agent-readable |

## Report key

`ops.ai-agent-activity` is under the `ops.` prefix and is denied by `AgentReportPolicy.NeverPrefixes`.
