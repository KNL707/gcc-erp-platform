using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Campaign;

public sealed class CampaignResponseToLeadDefinition : IReportDefinition
{
    public string Key => "campaign.response-to-lead";
    public string Module => "Campaign";
    public string Title => "Response to Lead";
    public string RequiredPermission => "Report:Campaign.ResponseToLead";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("CampaignName", "Campaign", ReportColumnType.String),
        new("ResponseType", "Response", ReportColumnType.String),
        new("ContactLabel", "Contact", ReportColumnType.String),
        new("Notes", "Notes", ReportColumnType.String),
        new("RecordedAt", "Recorded", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("ConversionSignal", "Lead Signal", ReportColumnType.String),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("ResponseType", "Response", ReportFilterType.Select,
        [
            "Interested", "NotInterested", "RequestedDemo", "Unsubscribed"
        ]),
        new("LeadSignalsOnly", "Lead signals only", ReportFilterType.Select, ["Yes"]),
        new("FromDate", "From date", ReportFilterType.Date),
        new("ToDate", "To date", ReportFilterType.Date),
    ];
}
