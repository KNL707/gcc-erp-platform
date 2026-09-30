using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Sales;

public sealed class SalesQuoteRegisterDefinition : IReportDefinition
{
    public string Key => "sales.quote-register";
    public string Module => "Sales";
    public string Title => "Quote Register";
    public string RequiredPermission => "Report:Sales.QuoteRegister";

    public IReadOnlyList<ReportColumn> Columns { get; } =
    [
        new("QuoteNumber", "Quote #", ReportColumnType.String),
        new("Status", "Status", ReportColumnType.String),
        new("TotalAmount", "Line Total", ReportColumnType.Currency, "C2"),
        new("CustomerTotal", "Customer Total", ReportColumnType.Currency, "C2"),
        new("DiscountPct", "Discount %", ReportColumnType.Percentage, "N1"),
        new("ValidUntil", "Valid Until", ReportColumnType.Date, "yyyy-MM-dd"),
        new("OpportunityId", "Opportunity", ReportColumnType.Guid),
        new("AccountId", "Account", ReportColumnType.Guid),
        new("SalesRepUserId", "Sales Rep", ReportColumnType.Guid),
    ];

    public IReadOnlyList<ReportFilter> Filters { get; } =
    [
        new("Status", "Status", ReportFilterType.Select,
        [
            "Draft", "Issued", "Accepted", "Rejected", "Expired"
        ]),
        new("ValidFrom", "Valid from", ReportFilterType.Date),
        new("ValidTo", "Valid to", ReportFilterType.Date),
    ];
}
