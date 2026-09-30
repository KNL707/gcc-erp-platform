using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Ops;

public sealed class OpsAuditActivityDefinition : IReportDefinition
{
    public string Key => "ops.audit-activity";
    public string Module => "Ops";
    public string Title => "Audit Activity";
    public string RequiredPermission => "Report:Ops.AuditActivity";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("OccurredAt", "When", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("SourceContext", "Context", ReportColumnType.String),
        new("Action", "Action", ReportColumnType.String),
        new("ActorDisplayName", "Actor", ReportColumnType.String),
        new("ActorEmail", "Actor Email", ReportColumnType.String),
        new("EntityType", "Entity Type", ReportColumnType.String),
        new("EntityDescription", "Entity", ReportColumnType.String),
        new("BusinessUnitId", "BU", ReportColumnType.Guid),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("SourceContext", "Context contains", ReportFilterType.Text),
        new("Action", "Action contains", ReportFilterType.Text),
        new("FromDate", "From date", ReportFilterType.Date),
        new("ToDate", "To date", ReportFilterType.Date),
    ];
}
