# Fix: Duplicate endpoint name AcceptLeadFitScoreSuggestion

## Cause
- `CrmEndpoints.cs` registers **POST** `/api/crm/leads/{id}/accept-fit-score` with `.WithName("AcceptLeadFitScoreSuggestion")`
- `CrmAiEndpoints.cs` registers **PUT** same path with the **same** `.WithName(...)`
- ASP.NET requires endpoint **names** to be globally unique

## Canonical API
Web client `CrmFitScoreApi` uses **PUT** + `?tenantId=` — keep `CrmAiEndpoints` PUT only.

## Local fix (CrmEndpoints.cs)
Delete the entire block labeled roughly:

```csharp
        // ── P5-06: accept AI fit score as readiness ───────────────────────────
        group.MapPost("/leads/{id:guid}/accept-fit-score", async (
            ...
        }).WithName("AcceptLeadFitScoreSuggestion");
```

Leave `app.MapCrmAiEndpoints();` in Program.cs.

After delete, rebuild and restart API — routing error should disappear.
