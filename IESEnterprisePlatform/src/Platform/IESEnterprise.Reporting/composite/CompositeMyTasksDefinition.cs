using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Composite;

public sealed class CompositeMyTasksDefinition : IReportDefinition
{
    public string Key => "composite.my-tasks";
    public string Module => "Composite";
    public string Title => "My Tasks";
    public string RequiredPermission => "Report:Composite.MyTasks";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("Subject", "Subject", ReportColumnType.String),
        new("Status", "Status", ReportColumnType.String),
        new("RelatedEntityType", "Related To", ReportColumnType.String),
        new("RelatedEntityId", "Related Id", ReportColumnType.Guid),
        new("DueAt", "Due", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("AssignedToUserId", "Assignee", ReportColumnType.Guid),
        new("CreatedAt", "Created", ReportColumnType.DateTime, "yyyy-MM-dd"),
        new("Overdue", "Overdue", ReportColumnType.String),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("AssignedToUserId", "Assignee user id", ReportFilterType.Text),
        new("Status", "Status", ReportFilterType.Select, ["Open", "Completed", "Cancelled"]),
        new("OverdueOnly", "Overdue only", ReportFilterType.Select, ["Yes"]),
    ];
}
