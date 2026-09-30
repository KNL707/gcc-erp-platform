using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Enterprise;

public sealed class EnterpriseBuDirectoryDefinition : IReportDefinition
{
    public string Key => "enterprise.bu-directory";
    public string Module => "Enterprise";
    public string Title => "Business Unit Directory";
    public string RequiredPermission => "Report:Enterprise.BuDirectory";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("Name", "Name", ReportColumnType.String),
        new("Description", "Description", ReportColumnType.String),
        new("Status", "Status", ReportColumnType.String),
        new("IsPrimary", "Primary", ReportColumnType.String),
        new("DivisionId", "Division", ReportColumnType.Guid),
        new("LegalReportingUnitId", "Legal RU", ReportColumnType.Guid),
        new("CreatedAt", "Created", ReportColumnType.DateTime, "yyyy-MM-dd"),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("Status", "Status", ReportFilterType.Select, ["Active", "Inactive"]),
        new("PrimaryOnly", "Primary only", ReportFilterType.Select, ["Yes"]),
    ];
}
