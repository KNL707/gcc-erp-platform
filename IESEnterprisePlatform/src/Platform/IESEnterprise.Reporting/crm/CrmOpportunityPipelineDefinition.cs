using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Crm;

public sealed class CrmOpportunityPipelineDefinition : IReportDefinition
{
    public string Key => "crm.opportunity-pipeline";
    public string Module => "CRM";
    public string Title => "Opportunity Pipeline";
    public string RequiredPermission => "Report:CRM.OpportunityPipeline";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("Title", "Opportunity", ReportColumnType.String),
        new("Status", "Stage", ReportColumnType.String),
        new("EstimatedValue", "Value", ReportColumnType.Currency, "C2"),
        new("Currency", "Currency", ReportColumnType.String),
        new("AssignedTo", "Owner", ReportColumnType.String),
        new("ExpectedCloseDate", "Expected Close", ReportColumnType.Date, "yyyy-MM-dd"),
        new("CreatedAt", "Created", ReportColumnType.DateTime, "yyyy-MM-dd"),
        new("ClosedAt", "Closed", ReportColumnType.DateTime, "yyyy-MM-dd"),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("Status", "Stage", ReportFilterType.Select,
        [
            "Prospecting", "Qualification", "Proposal", "Negotiation", "ClosedWon", "ClosedLost"
        ]),
        new("FromDate", "From date", ReportFilterType.Date),
        new("ToDate", "To date", ReportFilterType.Date),
    ];
}
