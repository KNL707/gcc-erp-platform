namespace IESEnterprise.Web.Models;

// RPT-D — separate from ApiClient.cs to avoid merge conflicts (decision D6).

public sealed record ReportCatalogItemDto(
    string Key,
    string Module,
    string Title,
    string RequiredPermission,
    IReadOnlyList<ReportColumnDto> Columns,
    IReadOnlyList<ReportFilterDto> Filters);

public sealed record ReportColumnDto(
    string Field,
    string Header,
    string Type,
    string? Format,
    bool Exportable,
    bool Sortable);

public sealed record ReportFilterDto(
    string Key,
    string Label,
    string Type,
    IReadOnlyList<string>? Options,
    bool Required);

public sealed record ReportRunRequestDto(
    Guid TenantId,
    Guid BusinessUnitId,
    bool AllMyBusinesses,
    Dictionary<string, string> Filters,
    int Page,
    int PageSize,
    string? SortBy,
    bool Desc);

public sealed record ReportResultDto(
    IReadOnlyList<Dictionary<string, object?>> Rows,
    int TotalCount,
    Dictionary<string, decimal>? Totals,
    DateTimeOffset GeneratedAt);

public sealed record ReportExportResult(
    byte[] Bytes,
    string ContentType,
    string FileName);
