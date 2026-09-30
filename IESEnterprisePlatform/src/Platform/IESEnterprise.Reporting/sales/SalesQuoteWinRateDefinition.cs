using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Sales;

public sealed class SalesQuoteWinRateDefinition : IReportDefinition
{
    public string Key => "sales.quote-win-rate";
    public string Module => "Sales";
    public string Title => "Quote Win Rate";
    public string RequiredPermission => "Report:Sales.QuoteWinRate";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("Status", "Status", ReportColumnType.String),
        new("QuoteCount", "Quotes", ReportColumnType.Integer),
        new("CustomerTotal", "Customer Total", ReportColumnType.Currency, "C2"),
        new("PctOfTotal", "% of Quotes", ReportColumnType.Percentage, "N1"),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("ValidFrom", "Valid from", ReportFilterType.Date),
        new("ValidTo", "Valid to", ReportFilterType.Date),
    ];
}
