using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Crm;

public sealed class CrmOpportunityWonLostDefinition : IReportDefinition
{
    public string Key => "crm.opportunity-won-lost";
    public string Module => "CRM";
    public string Title => "Opportunity Won / Lost";
    public string RequiredPermission => "Report:CRM.OpportunityWonLost";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("Title", "Opportunity", ReportColumnType.String),
        new("Status", "Outcome", ReportColumnType.String),
        new("EstimatedValue", "Value", ReportColumnType.Currency, "C2"),
        new("AssignedTo", "Owner", ReportColumnType.String),
        new("ExpectedCloseDate", "Expected Close", ReportColumnType.Date, "yyyy-MM-dd"),
        new("ClosedAt", "Closed", ReportColumnType.DateTime, "yyyy-MM-dd"),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("Outcome", "Outcome", ReportFilterType.Select, ["ClosedWon", "ClosedLost"]),
        new("FromDate", "Closed from", ReportFilterType.Date),
        new("ToDate", "Closed to", ReportFilterType.Date),
    ];
}
