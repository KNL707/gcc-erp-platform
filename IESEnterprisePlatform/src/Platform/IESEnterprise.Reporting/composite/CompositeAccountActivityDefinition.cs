using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Composite;

public sealed class CompositeAccountActivityDefinition : IReportDefinition
{
    public string Key => "composite.account-activity";
    public string Module => "Composite";
    public string Title => "Account Activity (360)";
    public string RequiredPermission => "Report:Composite.AccountActivity";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("Type", "Type", ReportColumnType.String),
        new("Status", "Status", ReportColumnType.String),
        new("Subject", "Subject", ReportColumnType.String),
        new("AccountName", "Account", ReportColumnType.String),
        new("AssigneeName", "Assignee", ReportColumnType.String),
        new("DueAt", "Due", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("OccurredAt", "Occurred", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("CreatedAt", "Created", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        // Key AccountId is special-cased in ReportViewer as a searchable account dropdown
        new("AccountId", "Account", ReportFilterType.Text),
        new("Type", "Type", ReportFilterType.Select,
        [
            "Task", "Call", "Meeting", "Note", "Email", "WhatsAppMessage"
        ]),
        new("FromDate", "From date", ReportFilterType.Date),
        new("ToDate", "To date", ReportFilterType.Date),
    ];
}
