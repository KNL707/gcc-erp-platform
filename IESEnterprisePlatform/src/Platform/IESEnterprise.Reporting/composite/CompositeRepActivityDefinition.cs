using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Composite;

public sealed class CompositeRepActivityDefinition : IReportDefinition
{
    public string Key => "composite.rep-activity";
    public string Module => "Composite";
    public string Title => "Rep Activity";
    public string RequiredPermission => "Report:Composite.RepActivity";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("RepName", "Rep", ReportColumnType.String),
        new("Email", "Email", ReportColumnType.String),
        new("Tasks", "Tasks", ReportColumnType.Integer),
        new("Calls", "Calls", ReportColumnType.Integer),
        new("Meetings", "Meetings", ReportColumnType.Integer),
        new("Notes", "Notes", ReportColumnType.Integer),
        new("WhatsApp", "WhatsApp", ReportColumnType.Integer),
        new("OpenTasks", "Open Tasks", ReportColumnType.Integer),
        new("Completed", "Completed", ReportColumnType.Integer),
        new("Total", "Total", ReportColumnType.Integer),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("FromDate", "From date", ReportFilterType.Date),
        new("ToDate", "To date", ReportFilterType.Date),
    ];
}
