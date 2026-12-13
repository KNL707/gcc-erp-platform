using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Ops;

/// <summary>
/// Human-only AI agent activity report. Key is under ops. so AgentReportPolicy denies agents.
/// </summary>
public sealed class OpsAiAgentActivityDefinition : IReportDefinition
{
    public string Key => "ops.ai-agent-activity";
    public string Module => "Ops";
    public string Title => "AI Agent Activity";
    public string RequiredPermission => "Report:Ops.AuditActivity";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("OccurredAt", "When", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("Feature", "Feature", ReportColumnType.String),
        new("Path", "Path", ReportColumnType.String),
        new("Action", "Action", ReportColumnType.String),
        new("EntityType", "Entity Type", ReportColumnType.String),
        new("EntityDescription", "Entity", ReportColumnType.String),
        new("ActorDisplayName", "Actor", ReportColumnType.String),
        new("ChangeOrigin", "Origin", ReportColumnType.String),
        new("AiCorrelationId", "Correlation", ReportColumnType.Guid),
        new("BusinessUnitId", "BU", ReportColumnType.Guid),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("Feature", "Feature contains", ReportFilterType.Text),
        new("Path", "Path", ReportFilterType.Text),
        new("FromDate", "From date", ReportFilterType.Date),
        new("ToDate", "To date", ReportFilterType.Date),
    ];
}
