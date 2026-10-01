using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Sales;

public sealed class SalesTerritoryCoverageDefinition : IReportDefinition
{
    public string Key => "sales.territory-coverage";
    public string Module => "Sales";
    public string Title => "Territory & Rep Coverage";
    public string RequiredPermission => "Report:Sales.TerritoryCoverage";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("TerritoryName", "Territory", ReportColumnType.String),
        new("TerritoryType", "Type", ReportColumnType.String),
        new("Scope", "Scope", ReportColumnType.String),
        new("TerritoryActive", "Territory Active", ReportColumnType.String),
        new("RepName", "Rep", ReportColumnType.String),
        new("RepEmail", "Email", ReportColumnType.String),
        new("RepUserId", "User Id", ReportColumnType.Guid),
        new("RepActive", "Rep Active", ReportColumnType.String),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("ActiveOnly", "Active only", ReportFilterType.Select, ["Yes"]),
        new("TerritoryType", "Type", ReportFilterType.Select,
        [
            "Geographic", "Industry", "AccountBased"
        ]),
    ];
}
