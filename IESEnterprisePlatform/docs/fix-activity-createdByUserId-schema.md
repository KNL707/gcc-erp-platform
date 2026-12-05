# Fix: activity `createdByUserId` catalog/registry drift

## Failure

`Schemas_must_match_between_catalog_and_registry` reported `createdByUserId` **present in registry only** for:

- `activity_create_task`
- `activity_log_call`
- `activity_schedule_call`
- `activity_log_meeting`
- `activity_create_note`

## Decision

`createdByUserId` is **server-injected** (authenticated user / workflow requester), same pattern as `crm_advance_opportunity_stage.changedByUserId`. It must **not** appear in the LLM JSON schema in either catalog or registry.

## Catalog (repo)

`McpToolCatalog` activity schemas no longer list `createdByUserId`.

## Registry (local — required)

In `AiToolRegistry.cs` for each activity `Register(...)`:

1. **Remove** `("createdByUserId", "string", true)` from `Schema(...)`.
2. **Pass** `createdByUserId: currentUser.UserId.Value` (or your `ICurrentUserContext` id property) into `ActivityTools.*` — do not read it from the JSON args.

Example for task:

```csharp
Register("activity_create_task", "...",
    isWrite: true,
    Schema(("relatedEntityType", "string", true), ("relatedEntityId", "string", true),
           ("subject", "string", true), ("dueAt", "string", true),
           ("assignedToUserId", "string", true),
           ("description", "string", false)),
    async (a, ct) => await ActivityTools.ActivityCreateTask(
        context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
        relatedEntityType: a.GetProperty("relatedEntityType").GetString()!,
        relatedEntityId: a.GetProperty("relatedEntityId").GetGuid(),
        subject: a.GetProperty("subject").GetString()!,
        dueAt: a.GetProperty("dueAt").GetDateTimeOffset(),
        assignedToUserId: a.GetProperty("assignedToUserId").GetGuid(),
        createdByUserId: currentUser.UserId.Value,  // server-injected
        description: OptStr(a, "description"), ct: ct));
```

Repeat for log_call / schedule_call / log_meeting / create_note.

## Executor (when wired)

Inject `run.RequestedByUserId` as `createdByUserId`; do not require it in ArgsJson.

## Re-run

```powershell
dotnet test tests/IESEnterprise.Architecture.Tests --filter "FullyQualifiedName~AiToolCatalogSyncTests"
```
