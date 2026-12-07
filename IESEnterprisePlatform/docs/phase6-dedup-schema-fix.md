# Fix: crm_find_duplicate_candidates drift

## Cause
Registry had **two** `Register("crm_find_duplicate_candidates")` entries:
1. CrmDedupTools + `excludeLeadId`
2. CrmTools API + `leadId`

Catalog used `excludeLeadId`; executor reads `leadId`.

## Fix
- **One** registration only: `CrmTools.CrmFindDuplicateCandidates` with schema
  `leadId`, `email`, `phone`, `company`, `firstName`, `lastName` (all optional).
- Catalog aligned to the same schema.
- Executor already uses `leadId` — no change required.

## Local
If registry still has two blocks, delete the **CrmDedupTools** one and keep:

```csharp
        Register("crm_find_duplicate_candidates",
            "Read-only: finds possible duplicate leads by email/phone/company/name before convert.",
            isWrite: false,
            Schema(("leadId", "string", false), ("email", "string", false), ("phone", "string", false),
                   ("company", "string", false), ("firstName", "string", false), ("lastName", "string", false)),
            async (a, ct) => await CrmTools.CrmFindDuplicateCandidates(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                leadId: OptGuid(a, "leadId"), email: OptStr(a, "email"), phone: OptStr(a, "phone"),
                company: OptStr(a, "company"), firstName: OptStr(a, "firstName"), lastName: OptStr(a, "lastName"), ct: ct));
```

Or copy `artifacts/AiToolRegistry.P6-dedup-fix.cs`.
Pull catalog from branch after this commit.
