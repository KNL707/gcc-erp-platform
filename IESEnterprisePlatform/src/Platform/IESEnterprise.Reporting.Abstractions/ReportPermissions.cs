namespace IESEnterprise.Reporting.Abstractions;

/// <summary>
/// Central place for the report permission convention.
/// RPT-A reads these (and every IReportDefinition.RequiredPermission) when seeding.
/// </summary>
public static class ReportPermissions
{
    /// <summary>Required to export any report (in addition to the report's own permission).</summary>
    public const string Export = "Report:Export";

    /// <summary>
    /// Builds the standard permission key for a report.
    /// Example: ReportPermissions.For("CRM", "LeadPipeline") → "Report:CRM.LeadPipeline".
    /// </summary>
    public static string For(string module, string name) => $"Report:{module}.{name}";
}
