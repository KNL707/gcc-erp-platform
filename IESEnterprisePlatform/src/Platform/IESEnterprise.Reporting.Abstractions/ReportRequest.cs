namespace IESEnterprise.Reporting.Abstractions;

/// <summary>
/// Client-supplied parameters for a report run or export.
/// BU scope is intentionally incomplete: the pipeline (RPT-C) expands
/// <see cref="AllMyBusinesses"/> and intersects with the caller's allowed_bus
/// before the handler ever sees the request.
/// </summary>
public sealed record ReportRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    bool AllMyBusinesses,
    IReadOnlyDictionary<string, string> Filters,
    int Page,
    int PageSize,
    string? SortBy,
    bool Desc);
