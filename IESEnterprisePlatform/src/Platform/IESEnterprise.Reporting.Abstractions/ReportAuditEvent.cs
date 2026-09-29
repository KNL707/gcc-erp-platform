namespace IESEnterprise.Reporting.Abstractions;

/// <summary>
/// Payload written by <see cref="IReportAuditWriter"/> for every run and export.
/// Mapped onto <c>RecordAuditEntryCommand</c> by the RPT-B implementation.
/// </summary>
public sealed record ReportAuditEvent(
    Guid TenantId,
    Guid? BusinessUnitId,
    string ReportKey,
    string Action,                          // "Run" | "Export"
    string? ExportFormat,                   // null for Run; "xlsx" | "csv" | "pdf" for Export
    IReadOnlyDictionary<string, string> Filters,
    int RowCount,
    Guid UserId,
    string? UserDisplayName,
    DateTimeOffset OccurredAt);
