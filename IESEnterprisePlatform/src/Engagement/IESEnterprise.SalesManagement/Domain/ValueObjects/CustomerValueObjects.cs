using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

public sealed record CustomerId(Guid Value)
{
    public static CustomerId New() => new(Guid.NewGuid());
}

public sealed record CustomerContactId(Guid Value)
{
    public static CustomerContactId New() => new(Guid.NewGuid());
}

public sealed record CustomerAddressId(Guid Value)
{
    public static CustomerAddressId New() => new(Guid.NewGuid());
}

/// <summary>Customer lifecycle status. Persist with explicit ValueConverter&lt;CustomerStatus,string&gt; (rule 5.19).</summary>
public enum CustomerStatus
{
    Active = 0,
    Inactive = 1,
    Blocked = 2,
    Merged = 3
}

/// <summary>Address role. Persist with explicit ValueConverter.</summary>
public enum CustomerAddressType
{
    Billing = 0,
    Shipping = 1,
    Other = 2
}
