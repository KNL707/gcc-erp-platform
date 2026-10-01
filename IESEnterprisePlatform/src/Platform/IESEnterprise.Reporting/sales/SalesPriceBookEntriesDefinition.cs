using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Sales;

public sealed class SalesPriceBookEntriesDefinition : IReportDefinition
{
    public string Key => "sales.price-book-entries";
    public string Module => "Sales";
    public string Title => "Price Book Entries";
    public string RequiredPermission => "Report:Sales.PriceBookEntries";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("PriceBookName", "Price Book", ReportColumnType.String),
        new("Version", "Version", ReportColumnType.Integer),
        new("BookActive", "Book Active", ReportColumnType.String),
        new("EffectiveFrom", "Effective From", ReportColumnType.Date, "yyyy-MM-dd"),
        new("EffectiveTo", "Effective To", ReportColumnType.Date, "yyyy-MM-dd"),
        new("ProductName", "Product", ReportColumnType.String),
        new("UnitPrice", "Unit Price", ReportColumnType.Currency, "C2"),
        new("CurrencyCode", "Currency", ReportColumnType.String),
        new("Scope", "Scope", ReportColumnType.String),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("ActiveOnly", "Active books only", ReportFilterType.Select, ["Yes"]),
        new("PriceBookName", "Book name contains", ReportFilterType.Text),
    ];
}
