namespace IESEnterprise.Reporting.Abstractions;

/// <summary>
/// Metadata that fully describes a report. One implementation per report.
/// Discovered by assembly scanning (RPT-C).
/// </summary>
public interface IReportDefinition
{
    /// <summary>Stable unique key, e.g. "crm.lead-pipeline".</summary>
    string Key { get; }

    /// <summary>Module name used for grouping in the Reports hub (e.g. "CRM").</summary>
    string Module { get; }

    /// <summary>Human-readable title shown in the UI and PDF header.</summary>
    string Title { get; }

    /// <summary>
    /// Permission required to see and run this report.
    /// Convention: <c>Report:&lt;Module&gt;.&lt;Name&gt;</c> (e.g. "Report:CRM.LeadPipeline").
    /// </summary>
    string RequiredPermission { get; }

    IReadOnlyList<ReportColumn> Columns { get; }

    IReadOnlyList<ReportFilter> Filters { get; }
}
