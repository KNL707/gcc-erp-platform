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

/// <summary>Site-use roles (CM-4). Billing/Shipping remain primary commercial defaults.</summary>
public enum CustomerAddressType
{
    Billing = 0,
    Shipping = 1,
    Other = 2,
    Registered = 3,
    Service = 4
}

/// <summary>CM-4 — contact point usage (at most one primary overall; usage tags preference).</summary>
public enum ContactUsage
{
    General = 0,
    Billing = 1,
    Sales = 2,
    Support = 3,
    Invoicing = 4
}

/// <summary>CM-3/CM-4 — shared hierarchy depth cap for Customer parent chain.</summary>
public static class CustomerHierarchyLimits
{
    public const int MaxDepth = 5;
}
