# RPT-0 — Reporting Contract Freeze

**Status:** FROZEN  
**Date:** 2026-09-29  
**Project:** `src/Platform/IESEnterprise.Reporting.Abstractions`

Any change to the public surface below requires a numbered contract amendment announced to all open Wave 1 / Wave 2 sessions.

---

## Frozen public surface

### Enums
- `ReportColumnType` — String, Integer, Decimal, Currency, Percentage, Date, DateTime, Boolean, Guid
- `ReportFilterType` — Text, Number, Date, DateRange, Boolean, Select, MultiSelect, BusinessUnit

### Records
- `ReportColumn(string Field, string Header, ReportColumnType Type, string? Format = null, bool Exportable = true, bool Sortable = true)`
- `ReportFilter(string Key, string Label, ReportFilterType Type, IReadOnlyList<string>? Options = null, bool Required = false)`
- `ReportRequest(Guid TenantId, Guid BusinessUnitId, bool AllMyBusinesses, IReadOnlyDictionary<string,string> Filters, int Page, int PageSize, string? SortBy, bool Desc)`
- `ReportResult(IReadOnlyList<IReadOnlyDictionary<string,object?>> Rows, int TotalCount, IReadOnlyDictionary<string,decimal>? Totals, DateTimeOffset GeneratedAt)`
- `ReportAuditEvent(Guid TenantId, Guid? BusinessUnitId, string ReportKey, string Action, string? ExportFormat, IReadOnlyDictionary<string,string> Filters, int RowCount, Guid UserId, string? UserDisplayName, DateTimeOffset OccurredAt)`

### Interfaces
- `IReportDefinition` — Key, Module, Title, RequiredPermission, Columns, Filters
- `IReportHandler` — Key, `RunAsync(request, effectiveBusinessUnitIds, ct)`
- `IReportExporter` — Format, ContentType, `ExportAsync(definition, result, ct)`
- `IReportRegistry` — All, Find(key)
- `IReportAuditWriter` — `WriteAsync(event, ct)`

### Constants
- `ReportPermissions.Export` = `"Report:Export"`
- `ReportPermissions.For(module, name)` → `"Report:{module}.{name}"`

---

## Default decisions (locked for Wave 1)

| # | Decision | Value |
|---|----------|-------|
| D1 | Multi-BU roll-up ("All my BUs") | Allowed; server expands from `allowed_bus` |
| D2 | PDF engine | QuestPDF (licence tier to be confirmed in RPT-B) |
| D3 | Sync export row cap | 50 000 |
| D4 | Composition project | New `IESEnterprise.Reporting` (no DbContext) |
| D5 | Scheduled / emailed reports | Out of scope for v1 |
| D6 | Report DTO location | Separate `ReportDtos.cs` (avoids merge conflicts on ApiClient.cs) |

---

## Architecture constraints (enforced later by tests)

- `IESEnterprise.Reporting.Abstractions` must have **zero** PackageReferences to:
  - Microsoft.EntityFrameworkCore*
  - Microsoft.AspNetCore*
  - MassTransit*
  - any SQL / OpenIddict / Identity packages
- Handlers receive only the **already-validated** `effectiveBusinessUnitIds` list.
- Export always re-executes the query server-side (rule 5.50).

---

## Next steps

Wave 1 sessions may now start in parallel:

- **RPT-A** — Permissions, seeding, backfill
- **RPT-B** — Export services + audit writer
- **RPT-C** — API pipeline + endpoints (only session that may edit Program.cs)
- **RPT-D** — Viewer UI + ApiClient (only session that may edit ApiClient.cs / MainLayout.razor)

Gate G1 (RPT-INT) opens only after A–D are complete and the two pilot reports pass the security checklist.
