using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Crm;

public sealed class CrmStalledLeadsDefinition : IReportDefinition
{
    public string Key => "crm.stalled-leads";
    public string Module => "CRM";
    public string Title => "Stalled Leads";
    public string RequiredPermission => "Report:CRM.StalledLeads";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("Name", "Lead", ReportColumnType.String),
        new("Status", "Status", ReportColumnType.String),
        new("CreatedAt", "Created", ReportColumnType.DateTime, "yyyy-MM-dd"),
        new("DaysOpen", "Days Open", ReportColumnType.Integer),
        new("EstimatedValue", "Est. Value", ReportColumnType.Currency, "C2"),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("MinDaysOpen", "Min days open", ReportFilterType.Text),
        new("Status", "Status", ReportFilterType.Select, ["New", "Working", "Qualified"]),
    ];
}
