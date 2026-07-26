using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

// FILE-MERGE NOTE: a SalesValueConverters class already exists in this
// context (used by PriceList/Quote/SalesMethod configs). These CPQ
// converters should be merged into it as additional static readonly fields
// rather than left as a separate class — kept separate here only because
// the existing file wasn't available to edit directly. One instance per VO,
// reused everywhere it's needed — never an inline lambda on top of a named
// converter (rule 5.19's double-HasConversion crash).
public static class SalesCpqValueConverters
{
    public static readonly ValueConverter<TenantId, Guid> TenantIdConverter =
        new(id => id.Value, v => new TenantId(v));

    public static readonly ValueConverter<ProductId, Guid> ProductIdConverter =
        new(id => id.Value, v => new ProductId(v));

    public static readonly ValueConverter<ProductId?, Guid?> NullableProductIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new ProductId(v.Value));

    public static readonly ValueConverter<ProductAttributeId, Guid> ProductAttributeIdConverter =
        new(id => id.Value, v => new ProductAttributeId(v));

    public static readonly ValueConverter<ProductFamilyId, Guid> ProductFamilyIdConverter =
        new(id => id.Value, v => new ProductFamilyId(v));

    public static readonly ValueConverter<ProductFamilyId?, Guid?> NullableProductFamilyIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new ProductFamilyId(v.Value));

    public static readonly ValueConverter<HardwareTypeId?, Guid?> NullableHardwareTypeIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new HardwareTypeId(v.Value));

    public static readonly ValueConverter<CpuSpecificationId?, Guid?> NullableCpuSpecificationIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new CpuSpecificationId(v.Value));

    public static readonly ValueConverter<RegionId?, Guid?> NullableRegionIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new RegionId(v.Value));

    public static readonly ValueConverter<PricingTableId?, Guid?> NullablePricingTableIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new PricingTableId(v.Value));

    public static readonly ValueConverter<CostScheduleId?, Guid?> NullableCostScheduleIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new CostScheduleId(v.Value));

    public static readonly ValueConverter<DiscountScheduleId?, Guid?> NullableDiscountScheduleIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new DiscountScheduleId(v.Value));

    public static readonly ValueConverter<CurrencyCode, string> CurrencyCodeConverter =
        new(c => c.Code, v => CurrencyCode.Create(v));

    public static readonly ValueConverter<ProductCostId, Guid> ProductCostIdConverter =
    new(id => id.Value, v => new ProductCostId(v));

    public static readonly ValueConverter<ProductBundleId, Guid> ProductBundleIdConverter =
        new(id => id.Value, v => new ProductBundleId(v));

    public static readonly ValueConverter<ProductBundleComponentId, Guid> ProductBundleComponentIdConverter =
        new(id => id.Value, v => new ProductBundleComponentId(v));

    public static readonly ValueConverter<PricingMethod, string> PricingMethodConverter =
        new(v => v.ToString(), v => Enum.Parse<PricingMethod>(v));

    public static readonly ValueConverter<SubscriptionPricingType?, string?> SubscriptionPricingTypeConverter =
        new(v => v == null ? null : v.ToString(),
            v => v == null ? null : Enum.Parse<SubscriptionPricingType>(v));

    public static readonly ValueConverter<BlockPricingDimension, string> BlockPricingDimensionConverter =
        new(v => v.ToString(), v => Enum.Parse<BlockPricingDimension>(v));

    public static readonly ValueConverter<PercentOfTotalBase?, string?> PercentOfTotalBaseConverter =
        new(v => v == null ? null : v.ToString(),
            v => v == null ? null : Enum.Parse<PercentOfTotalBase>(v));

    public static readonly ValueConverter<TermDiscountLevel?, string?> TermDiscountLevelConverter =
        new(v => v == null ? null : v.ToString(),
            v => v == null ? null : Enum.Parse<TermDiscountLevel>(v));

    public static readonly ValueConverter<AssetConversionBehavior, string> AssetConversionBehaviorConverter =
        new(v => v.ToString(), v => Enum.Parse<AssetConversionBehavior>(v));

    public static readonly ValueConverter<AssetAmendmentBehavior?, string?> AssetAmendmentBehaviorConverter =
        new(v => v == null ? null : v.ToString(),
            v => v == null ? null : Enum.Parse<AssetAmendmentBehavior>(v));

    public static readonly ValueConverter<SubscriptionType, string> SubscriptionTypeConverter =
        new(v => v.ToString(), v => Enum.Parse<SubscriptionType>(v));

    public static readonly ValueConverter<ChargeType, string> ChargeTypeConverter =
        new(v => v.ToString(), v => Enum.Parse<ChargeType>(v));

    public static readonly ValueConverter<BillingType?, string?> BillingTypeConverter =
        new(v => v == null ? null : v.ToString(),
            v => v == null ? null : Enum.Parse<BillingType>(v));

    public static readonly ValueConverter<ProductAttributeType, string> ProductAttributeTypeConverter =
        new(v => v.ToString(), v => Enum.Parse<ProductAttributeType>(v));

    public static readonly ValueConverter<PriceRuleOperator, string> PriceRuleOperatorConverter =
        new(v => v.ToString(), v => Enum.Parse<PriceRuleOperator>(v));

}