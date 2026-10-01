using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Composite;

/// <summary>
/// Account 360 activity timeline (ActivityLog only — no cross-context joins).
/// Filter by RelatedEntityId for a single account.
/// </summary>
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
        new("RelatedEntityId", "Account Id", ReportColumnType.Guid),
        new("AssignedToUserId", "Assignee", ReportColumnType.Guid),
        new("DueAt", "Due", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("OccurredAt", "Occurred", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("CreatedAt", "Created", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("AccountId", "Account id", ReportFilterType.Text),
        new("Type", "Type", ReportFilterType.Select,
        [
            "Task", "Call", "Meeting", "Note", "Email", "WhatsAppMessage"
        ]),
        new("FromDate", "From date", ReportFilterType.Date),
        new("ToDate", "To date", ReportFilterType.Date),
    ];
}
