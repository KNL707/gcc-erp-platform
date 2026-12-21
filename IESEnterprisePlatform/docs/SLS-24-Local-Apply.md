# SLS-24 — Extend Activity (no new aggregate)

**Branch:** `feature/sls-15b-customer-master`  
**Date:** 2026-12-21

## Scope delivered (code)

| Area | Change |
|------|--------|
| `RelatedEntityType` | Added `Customer`, `Quote`, `SalesOrder`, `SalesContract` (values 5–8; existing 1–4 unchanged) |
| `Activity` | `ExternalSyncProvider`, `ExternalSyncId`, `ExternalSyncedAt` + `SetExternalSyncMetadata` |
| `ActivityConfiguration` | Maps sync columns; RelatedEntityType max length 30 |
| `ActivityRelatedEntityTypeParser` | No code change — `Enum.TryParse` picks up new names |
| `ActivityTools` | Descriptions list new related types |
| **No** `SalesActivity` aggregate | Confirmed |

API create/list already pass `relatedEntityType` as string — new values work once enum + migration land.

`ActivityTimeline` already takes `RelatedEntityType` as a string parameter — embed on Customer / Quote / Order / Contract workspaces:

```razor
<ActivityTimeline TenantId="@TenantId" BusinessUnitId="@BusinessUnitId"
                  RelatedEntityType="SalesOrder" RelatedEntityId="@OrderId" />
```

## Migration (ActivityLog)

```bash
dotnet ef migrations add AddActivityRelatedTypesAndSync \
  --project src/Engagement/IESEnterprise.ActivityLog \
  --startup-project <your-startup>
```

If `Up()` is empty, fill with AlterColumn RelatedEntityType nvarchar(30) + three nullable sync columns. See full SQL in commit / prior message. Apply Model/Pool/IesStrategy.

## DoD

- [ ] Migration applied (non-empty Up)
- [ ] Create task with `relatedEntityType=SalesOrder` succeeds via API
- [ ] Timeline loads for that order id
- [ ] No new SalesActivity table/project
