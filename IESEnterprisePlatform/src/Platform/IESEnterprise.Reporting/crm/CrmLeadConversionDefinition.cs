using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Crm;

/// <summary>
/// Lead conversion summary — one row per status with counts and conversion metrics.
/// </summary>
public sealed class CrmLeadConversionDefinition : IReportDefinition
{
    public string Key => "crm.lead-conversion";
    public string Module => "CRM";
    public string Title => "Lead Conversion";
    public string RequiredPermission => "Report:CRM.LeadConversion";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("Status", "Status", ReportColumnType.String),
        new("LeadCount", "Leads", ReportColumnType.Integer),
        new("EstimatedValue", "Est. Value", ReportColumnType.Currency, "C2"),
        new("PctOfTotal", "% of Total", ReportColumnType.Percentage, "N1"),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("FromDate", "From date", ReportFilterType.Date),
        new("ToDate", "To date", ReportFilterType.Date),
    ];
}
