namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

// ─── Strongly-typed IDs ───────────────────────────────────────────────────────

public sealed record SalesMethodId(Guid Value)
{
    public static SalesMethodId New() => new(Guid.NewGuid());
    public static SalesMethodId From(Guid value) => new(value);
}

public sealed record SalesTerritoryId(Guid Value)
{
    public static SalesTerritoryId New() => new(Guid.NewGuid());
    public static SalesTerritoryId From(Guid value) => new(value);
}

public sealed record QuoteId(Guid Value)
{
    public static QuoteId New() => new(Guid.NewGuid());
    public static QuoteId From(Guid value) => new(value);
}

public sealed record PriceListId(Guid Value)
{
    public static PriceListId New() => new(Guid.NewGuid());
    public static PriceListId From(Guid value) => new(value);
}

public sealed record SalesRepresentativeId(Guid Value)
{
    public static SalesRepresentativeId New() => new(Guid.NewGuid());
    public static SalesRepresentativeId From(Guid value) => new(value);
}

public sealed record PipelineEntryId(Guid Value)
{
    public static PipelineEntryId New() => new(Guid.NewGuid());
    public static PipelineEntryId From(Guid value) => new(value);
}

// ─── Enumerations ─────────────────────────────────────────────────────────────

public enum QuoteStatus
{
    Draft,
    Issued,
    Accepted,
    Rejected,
    Expired
}

public enum TerritoryType
{
    Geographic,
    Industry,
    AccountBased
}

public enum CommissionStatus
{
    Pending,
    Approved,
    Paid
}