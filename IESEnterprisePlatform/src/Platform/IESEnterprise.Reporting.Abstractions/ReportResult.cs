namespace IESEnterprise.Reporting.Abstractions;

/// <summary>
/// Universal report payload. Rows are dictionaries so a single viewer and a single
/// set of exporters can serve every report without per-report DTO mapping.
/// </summary>
public sealed record ReportResult(
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows,
    int TotalCount,
    IReadOnlyDictionary<string, decimal>? Totals,
    DateTimeOffset GeneratedAt);
