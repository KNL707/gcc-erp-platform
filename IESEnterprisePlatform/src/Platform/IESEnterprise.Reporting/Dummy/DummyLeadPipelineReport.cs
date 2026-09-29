using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Dummy;

/// <summary>
/// Temporary pilot definition used until the real CRM handler lands in Wave 2.
/// Allows catalog / permission / export smoke tests in G1.
/// </summary>
public sealed class DummyLeadPipelineDefinition : IReportDefinition
{
    public string Key => "crm.lead-pipeline";
    public string Module => "CRM";
    public string Title => "Lead Pipeline";
    public string RequiredPermission => ReportPermissions.For("CRM", "LeadPipeline");

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("LeadId", "Lead Id", ReportColumnType.Guid),
        new("Name", "Name", ReportColumnType.String),
        new("Status", "Status", ReportColumnType.String),
        new("CreatedAt", "Created", ReportColumnType.DateTime, "yyyy-MM-dd HH:mm"),
        new("EstimatedValue", "Est. Value", ReportColumnType.Currency, "C2")
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("Status", "Status", ReportFilterType.Select, ["New", "Working", "Qualified", "Disqualified"]),
        new("FromDate", "From", ReportFilterType.Date),
        new("ToDate", "To", ReportFilterType.Date)
    ];
}

public sealed class DummyLeadPipelineHandler : IReportHandler
{
    public string Key => "crm.lead-pipeline";

    public Task<ReportResult> RunAsync(
        ReportRequest request,
        IReadOnlyList<Guid> effectiveBusinessUnitIds,
        CancellationToken cancellationToken)
    {
        // Placeholder rows — real SQL arrives in RPT-CRM-1 / G1 pilot.
        var rows = new List<IReadOnlyDictionary<string, object?>>
        {
            new Dictionary<string, object?>
            {
                ["LeadId"] = Guid.NewGuid(),
                ["Name"] = "Acme Corp – Inquiry",
                ["Status"] = "Working",
                ["CreatedAt"] = DateTimeOffset.UtcNow.AddDays(-3),
                ["EstimatedValue"] = 12500m
            },
            new Dictionary<string, object?>
            {
                ["LeadId"] = Guid.NewGuid(),
                ["Name"] = "Beta LLC – Demo Request",
                ["Status"] = "New",
                ["CreatedAt"] = DateTimeOffset.UtcNow.AddDays(-1),
                ["EstimatedValue"] = 4200m
            }
        };

        return Task.FromResult(new ReportResult(
            Rows: rows,
            TotalCount: rows.Count,
            Totals: new Dictionary<string, decimal> { ["EstimatedValue"] = 16700m },
            GeneratedAt: DateTimeOffset.UtcNow));
    }
}
