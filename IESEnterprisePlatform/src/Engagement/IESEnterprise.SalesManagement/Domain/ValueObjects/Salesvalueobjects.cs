namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

// ── Strongly-typed IDs ────────────────────────────────────────────────────────

public sealed record SalesMethodId(Guid Value)
{
    public static SalesMethodId New() => new(Guid.NewGuid());
}

public sealed record SalesTerritoryId(Guid Value)
{
    public static SalesTerritoryId New() => new(Guid.NewGuid());
}

public sealed record SalesRepresentativeId(Guid Value)
{
    public static SalesRepresentativeId New() => new(Guid.NewGuid());
}

public sealed record QuoteId(Guid Value)
{
    public static QuoteId New() => new(Guid.NewGuid());
}

public sealed record PriceListId(Guid Value)
{
    public static PriceListId New() => new(Guid.NewGuid());
}

public sealed record PipelineEntryId(Guid Value)
{
    public static PipelineEntryId New() => new(Guid.NewGuid());
}

// ── Enumerations ──────────────────────────────────────────────────────────────

public enum QuoteStatus
{
    Draft    = 1,
    Issued   = 2,
    Accepted = 3,
    Rejected = 4,
    Expired  = 5,
}

public enum TerritoryType
{
    Geographic   = 1,
    Industry     = 2,
    AccountBased = 3,
}

public enum CommissionStatus
{
    Pending  = 1,
    Approved = 2,
    Paid     = 3,
}
public enum PriceRuleOperator
{
    Equals,
    NotEquals,
    Contains,
    GreaterThan,
    LessThan
}
public sealed record PriceBookId(Guid Value)
{
    public static PriceBookId New() => new(Guid.NewGuid());
}

public sealed record PriceBookEntryId(Guid Value)
{
    public static PriceBookEntryId New() => new(Guid.NewGuid());
}

public sealed record PriceRuleId(Guid Value)
{
    public static PriceRuleId New() => new(Guid.NewGuid());
}

public sealed record PriceRuleConditionId(Guid Value)
{
    public static PriceRuleConditionId New() => new(Guid.NewGuid());
}

public sealed record DiscountScheduleId(Guid Value)
{
    public static DiscountScheduleId New() => new(Guid.NewGuid());
}

public sealed record DiscountScheduleTierId(Guid Value)
{
    public static DiscountScheduleTierId New() => new(Guid.NewGuid());
}

