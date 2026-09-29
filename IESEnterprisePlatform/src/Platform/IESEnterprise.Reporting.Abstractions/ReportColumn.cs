namespace IESEnterprise.Reporting.Abstractions;

/// <summary>
/// Describes a single column that appears in both the on-screen grid and every export format.
/// </summary>
/// <param name="Field">Dictionary key used in <see cref="ReportResult.Rows"/>.</param>
/// <param name="Header">Human-readable column header.</param>
/// <param name="Type">Semantic type that drives formatting.</param>
/// <param name="Format">Optional format string (e.g. "N2", "yyyy-MM-dd", "C").</param>
/// <param name="Exportable">When false the column is hidden from exporters.</param>
/// <param name="Sortable">When false the column cannot be used for server-side sorting.</param>
public sealed record ReportColumn(
    string Field,
    string Header,
    ReportColumnType Type,
    string? Format = null,
    bool Exportable = true,
    bool Sortable = true);
