using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Campaign;

public sealed class CampaignSendAttemptLogDefinition : IReportDefinition
{
    public string Key => "campaign.send-attempt-log";
    public string Module => "Campaign";
    public string Title => "Send Attempt Log";
    public string RequiredPermission => "Report:Campaign.SendAttemptLog";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("CampaignName", "Campaign", ReportColumnType.String),
        new("Channel", "Channel", ReportColumnType.String),
        new("Status", "Status", ReportColumnType.String),
        new("VariantLabel", "Variant", ReportColumnType.String),
        new("ContactLabel", "Contact", ReportColumnType.String),
        new("SentAt", "Sent", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("DeliveredAt", "Delivered", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("OpenedAt", "Opened", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("ClickedAt", "Clicked", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("BouncedAt", "Bounced", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("ErrorMessage", "Error", ReportColumnType.String),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("Status", "Status", ReportFilterType.Select, ["Pending", "Sent", "Failed"]),
        new("Channel", "Channel", ReportFilterType.Select, ["Email", "WhatsApp"]),
        new("FromDate", "From date", ReportFilterType.Date),
        new("ToDate", "To date", ReportFilterType.Date),
    ];
}
