using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Crm;

public sealed class CrmLeadPipelineDefinition : IReportDefinition
{
    public string Key => "crm.lead-pipeline";            // must equal CrmLeadPipelineHandler.Key
    public string Module => "CRM";
    public string Title => "Lead Pipeline";
    public string RequiredPermission => "Report:CRM.LeadPipeline";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("Name",           "Lead",            ReportColumnType.String,   null),
        new("Status",         "Status",          ReportColumnType.String,   null),
        new("CreatedAt",      "Created",         ReportColumnType.DateTime, "yyyy-MM-dd"),
        new("EstimatedValue", "Estimated Value", ReportColumnType.Decimal,  "N2"),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("Status",   "Status",    ReportFilterType.Select, ["New", "Working", "Qualified", "Disqualified"]),
        new("FromDate", "From date", ReportFilterType.Date),
        new("ToDate",   "To date",   ReportFilterType.Date),
    ];
}