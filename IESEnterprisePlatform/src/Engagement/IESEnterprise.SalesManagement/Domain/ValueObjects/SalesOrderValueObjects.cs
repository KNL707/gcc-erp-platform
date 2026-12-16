namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

public sealed record SalesOrderId(Guid Value)
{
    public static SalesOrderId New() => new(Guid.NewGuid());
}

public sealed record CommissionPlanId(Guid Value)
{
    public static CommissionPlanId New() => new(Guid.NewGuid());
}

public sealed record CommissionRecordId(Guid Value)
{
    public static CommissionRecordId New() => new(Guid.NewGuid());
}

/// <summary>SalesOrder lifecycle (UBIQUITOUS_LANGUAGE / ADR-023).</summary>
public enum SalesOrderStatus
{
    Draft = 1,
    Confirmed = 2,
    Fulfilled = 3,
    Cancelled = 4,
}

/// <summary>Commission line kind — clawbacks are negative; historical lines never mutated.</summary>
public enum CommissionLineKind
{
    Earning = 1,
    Clawback = 2,
}
