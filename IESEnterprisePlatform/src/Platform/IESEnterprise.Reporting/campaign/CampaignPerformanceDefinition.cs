using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Campaign;

public sealed class CampaignPerformanceDefinition : IReportDefinition
{
    public string Key => "campaign.performance";
    public string Module => "Campaign";
    public string Title => "Campaign Performance";
    public string RequiredPermission => "Report:Campaign.Performance";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("Name", "Campaign", ReportColumnType.String),
        new("Status", "Status", ReportColumnType.String),
        new("Channel", "Channel", ReportColumnType.String),
        new("IsAbTest", "A/B", ReportColumnType.String),
        new("Sent", "Sent", ReportColumnType.Integer),
        new("Delivered", "Delivered", ReportColumnType.Integer),
        new("Opened", "Opened", ReportColumnType.Integer),
        new("Clicked", "Clicked", ReportColumnType.Integer),
        new("Bounced", "Bounced", ReportColumnType.Integer),
        new("Failed", "Failed", ReportColumnType.Integer),
        new("OpenRate", "Open %", ReportColumnType.Percentage, "N1"),
        new("ClickRate", "Click %", ReportColumnType.Percentage, "N1"),
        new("BounceRate", "Bounce %", ReportColumnType.Percentage, "N1"),
        new("BudgetAmount", "Planned budget", ReportColumnType.Currency, "C2"),
        new("CommittedAmount", "Committed", ReportColumnType.Currency, "C2"),
        new("ActualAmount", "Actual", ReportColumnType.Currency, "C2"),
        new("UtilizationPct", "Budget util %", ReportColumnType.Percentage, "N1"),
        new("CreatedAt", "Created", ReportColumnType.DateTime, "yyyy-MM-dd"),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("Status", "Status", ReportFilterType.Select,
        [
            "Draft", "Scheduled", "Sent", "Completed"
        ]),
        new("Channel", "Channel", ReportFilterType.Select,
        [
            "Email", "WhatsApp"
        ]),
        new("FromDate", "From date", ReportFilterType.Date),
        new("ToDate", "To date", ReportFilterType.Date),
    ];
}
