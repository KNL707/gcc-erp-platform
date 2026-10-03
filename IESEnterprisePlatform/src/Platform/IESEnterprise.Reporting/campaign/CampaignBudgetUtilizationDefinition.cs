using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Campaign;

/// <summary>
/// CAM-BUDGET-4 — planned vs committed/actual spend by campaign (SingleSend + Workflow).
/// </summary>
public sealed class CampaignBudgetUtilizationDefinition : IReportDefinition
{
    public string Key => "campaign.budget-utilization";
    public string Module => "Campaign";
    public string Title => "Campaign Budget Utilization";
    public string RequiredPermission => "Report:Campaign.BudgetUtilization";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("Kind", "Kind", ReportColumnType.String),
        new("Name", "Campaign", ReportColumnType.String),
        new("Status", "Status", ReportColumnType.String),
        new("Currency", "Currency", ReportColumnType.String),
        new("PlannedAmount", "Planned", ReportColumnType.Currency, "C2"),
        new("CommittedAmount", "Committed", ReportColumnType.Currency, "C2"),
        new("ActualAmount", "Actual", ReportColumnType.Currency, "C2"),
        new("RemainingAmount", "Remaining", ReportColumnType.Currency, "C2"),
        new("UtilizationPct", "Utilization %", ReportColumnType.Percentage, "N1"),
        new("SoftLimitExceeded", "Soft ≥80%", ReportColumnType.String),
        new("HardLimitExceeded", "Hard ≥100%", ReportColumnType.String),
        new("CreatedAt", "Created", ReportColumnType.DateTime, "yyyy-MM-dd"),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("Kind", "Kind", ReportFilterType.Select, ["SingleSend", "Workflow"]),
        new("SoftOnly", "Soft limit only", ReportFilterType.Select, ["Yes"]),
        new("HardOnly", "Hard limit only", ReportFilterType.Select, ["Yes"]),
        new("FromDate", "From date", ReportFilterType.Date),
        new("ToDate", "To date", ReportFilterType.Date),
    ];
}
