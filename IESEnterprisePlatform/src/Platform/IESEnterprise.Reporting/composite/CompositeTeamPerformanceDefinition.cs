using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Composite;

/// <summary>
/// Manager view: who is doing what across leads, opportunities, quotes, campaigns signals, and activities.
/// </summary>
public sealed class CompositeTeamPerformanceDefinition : IReportDefinition
{
    public string Key => "composite.team-performance";
    public string Module => "Composite";
    public string Title => "Team Performance (Sales & Marketing)";
    public string RequiredPermission => "Report:Composite.TeamPerformance";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("FullName", "Name", ReportColumnType.String),
        new("Email", "Email", ReportColumnType.String),
        new("Focus", "Focus", ReportColumnType.String),
        new("Roles", "Roles", ReportColumnType.String),
        new("Territories", "Territories", ReportColumnType.String),
        new("LeadsQualified", "Leads Qualified", ReportColumnType.Integer),
        new("CampaignLeads", "Campaign Leads", ReportColumnType.Integer),
        new("Opportunities", "Opportunities", ReportColumnType.Integer),
        new("OpenOpps", "Open Opps", ReportColumnType.Integer),
        new("WonOpps", "Won", ReportColumnType.Integer),
        new("PipelineValue", "Pipeline $", ReportColumnType.Currency, "C0"),
        new("Quotes", "Quotes", ReportColumnType.Integer),
        new("AcceptedQuotes", "Accepted Quotes", ReportColumnType.Integer),
        new("OpenTasks", "Open Tasks", ReportColumnType.Integer),
        new("OverdueTasks", "Overdue", ReportColumnType.Integer),
        new("Calls", "Calls", ReportColumnType.Integer),
        new("Meetings", "Meetings", ReportColumnType.Integer),
        new("WhatsAppTouches", "WhatsApp", ReportColumnType.Integer),
        new("ActivityTotal", "Activities", ReportColumnType.Integer),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("Focus", "Focus", ReportFilterType.Select, ["All", "Sales", "Marketing"]),
        new("ActiveUsersOnly", "Active users only", ReportFilterType.Select, ["Yes"]),
        new("FromDate", "From date", ReportFilterType.Date),
        new("ToDate", "To date", ReportFilterType.Date),
    ];
}
