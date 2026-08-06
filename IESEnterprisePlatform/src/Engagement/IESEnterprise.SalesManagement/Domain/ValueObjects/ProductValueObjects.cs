namespace IESEnterprise.SalesManagement.Domain.ValueObjects;

// Rule 5.7 — plain records, no IStronglyTypedId<> interface.

public sealed record ProductId(Guid Value)
{
    public static ProductId New() => new(Guid.NewGuid());
}

public sealed record ProductAttributeId(Guid Value)
{
    public static ProductAttributeId New() => new(Guid.NewGuid());
}

public sealed record ProductFamilyId(Guid Value)
{
    public static ProductFamilyId New() => new(Guid.NewGuid());
}

// Lookup-dimension IDs referenced by Product (nullable FKs). Per the domain
// model doc §3.5, these may instead be modeled as ProductAttribute rows with
// IsPricingDimension = true; kept as first-class IDs here to match the doc's
// dropdown fields (Hardware Type, CPU, Region) as delivered. Revisit if the
// attribute-driven approach turns out to be preferred once the Product
// Catalog UI (Session 5) is built.
public sealed record HardwareTypeId(Guid Value)
{
    public static HardwareTypeId New() => new(Guid.NewGuid());
}

public sealed record CpuSpecificationId(Guid Value)
{
    public static CpuSpecificationId New() => new(Guid.NewGuid());
}

public sealed record RegionId(Guid Value)
{
    public static RegionId New() => new(Guid.NewGuid());
}

public sealed record PricingTableId(Guid Value)
{
    public static PricingTableId New() => new(Guid.NewGuid());
}

public sealed record CostScheduleId(Guid Value)
{
    public static CostScheduleId New() => new(Guid.NewGuid());
}


/// <summary>
/// ISO 4217 currency code value object. Validates against the same GCC
/// currency set already supported by Money (Platform.SharedKernel) —
/// AED/SAR/BHD/USD — plus any others explicitly allowed at creation time.
/// NOTE: this is a Sales-local VO, not a shared type with EnterpriseStructure's
/// TaxRegistrationNumber (ADR-009) — no cross-context type reuse, per ADR-004.
/// </summary>
public sealed record CurrencyCode
{
    private static readonly HashSet<string> Supported = ["AED", "SAR", "BHD", "USD"];

    public string Code { get; }

    private CurrencyCode(string code) => Code = code;

    public static CurrencyCode Create(string code)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length != 3 || !Supported.Contains(normalized))
            throw new ArgumentException(
                $"'{code}' is not a supported currency code. Supported: {string.Join(", ", Supported)}",
                nameof(code));
        return new CurrencyCode(normalized);
    }

    public override string ToString() => Code;
}

public sealed record ProductBundleId(Guid Value)
{
    public static ProductBundleId New() => new(Guid.NewGuid());
}

public sealed record ProductBundleComponentId(Guid Value)
{
    public static ProductBundleComponentId New() => new(Guid.NewGuid());
}

public sealed record ProductCostId(Guid Value)
{
    public static ProductCostId New() => new(Guid.NewGuid());
}

public sealed record ProductCategoryId(Guid Value)
{
    public static ProductCategoryId New() => new(Guid.NewGuid());
}

public sealed record TagId(Guid Value)
{
    public static TagId New() => new(Guid.NewGuid());
}

public sealed record ProductTagId(Guid Value)
{
    public static ProductTagId New() => new(Guid.NewGuid());
}

public sealed record UnitOfMeasureId(Guid Value)
{
    public static UnitOfMeasureId New() => new(Guid.NewGuid());
}