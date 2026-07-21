using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

public sealed class Product : AggregateRoot<ProductId>
{
    // ── Identity & scope ────────────────────────────────────────────────────
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }   // Required — decision: Products are BU-linked

    // ── 1.2 Core Identity & Basic Information ──────────────────────────────
    public string Name { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public string? ProductCode { get; private set; }
    public Guid? PictureAssetId { get; private set; }
    public ProductFamilyId? ProductFamilyId { get; private set; }
    public HardwareTypeId? HardwareTypeId { get; private set; }
    public CurrencyCode CurrencyCode { get; private set; } = null!;
    public CpuSpecificationId? CpuSpecificationId { get; private set; }
    public RegionId? RegionId { get; private set; }

    // ── 1.3 Quantity Controls ───────────────────────────────────────────────
    public bool IsQuantityEditable { get; private set; }
    public int QuantityScale { get; private set; }
    public decimal DefaultQuantity { get; private set; }
    public decimal? BatchQuantity { get; private set; }

    // ── 1.4 Pricing Configuration ───────────────────────────────────────────
    public PricingMethod PricingMethod { get; private set; }
    public bool IsPricingMethodEditable { get; private set; }
    public bool IsPriceEditable { get; private set; }
    public SubscriptionPricingType? SubscriptionPricingType { get; private set; }
    public int? SubscriptionTermMonths { get; private set; }
    public PricingTableId? DefaultPricingTableId { get; private set; }
    public BlockPricingDimension BlockPricingDimension { get; private set; }
    public bool IsCostEditable { get; private set; }
    public CostScheduleId? CostScheduleId { get; private set; }
    public bool IsOptional { get; private set; }
    public bool IsPriceHiddenInSearch { get; private set; }
    public decimal? PercentOfTotalRate { get; private set; }
    public PercentOfTotalBase? PercentOfTotalBase { get; private set; }
    public string? PercentOfTotalCategory { get; private set; }
    public string? PercentOfTotalConstraint { get; private set; }
    public ProductId? PercentOfTotalTargetId { get; private set; }
    public bool IsIncludedInPercentOfTotal { get; private set; }
    public string? ExcludedFromPercentOfTotalCategory { get; private set; }

    // ── 1.5 Discounting Configuration ───────────────────────────────────────
    public bool IsNonDiscountable { get; private set; }
    public bool IsNonPartnerDiscountable { get; private set; }
    public DiscountScheduleId? DiscountScheduleId { get; private set; }
    public string? DiscountCategory { get; private set; }
    public DiscountScheduleId? TermDiscountScheduleId { get; private set; }
    public decimal? CompoundDiscountRate { get; private set; }
    public TermDiscountLevel? TermDiscountLevel { get; private set; }

    // ── 1.6 Workflow & Billing Configuration ────────────────────────────────
    public bool IsExcludedFromOpportunity { get; private set; }
    public bool IsHidden { get; private set; }
    public bool GeneratesContractedPrice { get; private set; }
    public AssetConversionBehavior AssetConversionBehavior { get; private set; }
    public AssetAmendmentBehavior? AssetAmendmentBehavior { get; private set; }
    public SubscriptionType SubscriptionType { get; private set; }
    public ChargeType ChargeType { get; private set; }
    public bool IsTaxable { get; private set; }
    public BillingType? BillingType { get; private set; }
    public string? TaxCode { get; private set; }

    // ── Child collections ─────────────────────────────────────────────────
    private readonly List<ProductAttribute> _attributes = [];
    public IReadOnlyList<ProductAttribute> Attributes => _attributes.AsReadOnly();

    private readonly List<ProductCost> _costTiers = [];
    public IReadOnlyList<ProductCost> CostTiers => _costTiers.AsReadOnly();

    // Rule 5.12 — EF constructor, always a NEW Guid, never Guid.Empty.
    private Product() : base(ProductId.New()) { }

    /// <summary>
    /// Factory. Required params first (matches existing Sales aggregate
    /// convention); everything else optional/nullable per rule 5.24 so this
    /// signature can grow without breaking callers.
    /// </summary>
    public static Product Create(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        CurrencyCode currencyCode,
        string? productCode = null,
        Guid? pictureAssetId = null,
        ProductFamilyId? productFamilyId = null,
        HardwareTypeId? hardwareTypeId = null,
        CpuSpecificationId? cpuSpecificationId = null,
        RegionId? regionId = null,
        bool isQuantityEditable = true,
        int quantityScale = 0,
        decimal defaultQuantity = 1.0m,
        decimal? batchQuantity = null,
        PricingMethod pricingMethod = PricingMethod.List,
        bool isPricingMethodEditable = false,
        bool isPriceEditable = false,
        SubscriptionPricingType? subscriptionPricingType = null,
        int? subscriptionTermMonths = null,
        PricingTableId? defaultPricingTableId = null,
        BlockPricingDimension blockPricingDimension = BlockPricingDimension.Quantity,
        bool isCostEditable = false,
        CostScheduleId? costScheduleId = null,
        bool isOptional = false,
        bool isPriceHiddenInSearch = false,
        decimal? percentOfTotalRate = null,
        PercentOfTotalBase? percentOfTotalBase = null,
        string? percentOfTotalCategory = null,
        string? percentOfTotalConstraint = null,
        ProductId? percentOfTotalTargetId = null,
        bool isIncludedInPercentOfTotal = false,
        string? excludedFromPercentOfTotalCategory = null,
        bool isNonDiscountable = false,
        bool isNonPartnerDiscountable = false,
        DiscountScheduleId? discountScheduleId = null,
        string? discountCategory = null,
        DiscountScheduleId? termDiscountScheduleId = null,
        decimal? compoundDiscountRate = null,
        TermDiscountLevel? termDiscountLevel = null,
        bool isExcludedFromOpportunity = false,
        bool isHidden = false,
        bool generatesContractedPrice = false,
        AssetConversionBehavior assetConversionBehavior = AssetConversionBehavior.OnePerQuoteLine,
        AssetAmendmentBehavior? assetAmendmentBehavior = null,
        SubscriptionType subscriptionType = SubscriptionType.Renewable,
        ChargeType chargeType = ChargeType.OneTime,
        bool isTaxable = true,
        BillingType? billingType = null,
        string? taxCode = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new SalesDomainException("Product name is required.");

        var product = new Product
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            Name = name.Trim(),
            IsActive = true,
            ProductCode = string.IsNullOrWhiteSpace(productCode) ? null : productCode.Trim(),
            PictureAssetId = pictureAssetId,
            ProductFamilyId = productFamilyId,
            HardwareTypeId = hardwareTypeId,
            CurrencyCode = currencyCode,
            CpuSpecificationId = cpuSpecificationId,
            RegionId = regionId,
            IsQuantityEditable = isQuantityEditable,
            QuantityScale = quantityScale,
            DefaultQuantity = defaultQuantity,
            BatchQuantity = batchQuantity,
            PricingMethod = pricingMethod,
            IsPricingMethodEditable = isPricingMethodEditable,
            IsPriceEditable = isPriceEditable,
            SubscriptionPricingType = subscriptionPricingType,
            SubscriptionTermMonths = subscriptionTermMonths,
            DefaultPricingTableId = defaultPricingTableId,
            BlockPricingDimension = blockPricingDimension,
            IsCostEditable = isCostEditable,
            CostScheduleId = costScheduleId,
            IsOptional = isOptional,
            IsPriceHiddenInSearch = isPriceHiddenInSearch,
            PercentOfTotalRate = percentOfTotalRate,
            PercentOfTotalBase = percentOfTotalBase,
            PercentOfTotalCategory = percentOfTotalCategory,
            PercentOfTotalConstraint = percentOfTotalConstraint,
            PercentOfTotalTargetId = percentOfTotalTargetId,
            IsIncludedInPercentOfTotal = isIncludedInPercentOfTotal,
            ExcludedFromPercentOfTotalCategory = excludedFromPercentOfTotalCategory,
            IsNonDiscountable = isNonDiscountable,
            IsNonPartnerDiscountable = isNonPartnerDiscountable,
            DiscountScheduleId = discountScheduleId,
            DiscountCategory = discountCategory,
            TermDiscountScheduleId = termDiscountScheduleId,
            CompoundDiscountRate = compoundDiscountRate,
            TermDiscountLevel = termDiscountLevel,
            IsExcludedFromOpportunity = isExcludedFromOpportunity,
            IsHidden = isHidden,
            GeneratesContractedPrice = generatesContractedPrice,
            AssetConversionBehavior = assetConversionBehavior,
            AssetAmendmentBehavior = assetAmendmentBehavior,
            SubscriptionType = subscriptionType,
            ChargeType = chargeType,
            IsTaxable = isTaxable,
            BillingType = billingType,
            TaxCode = taxCode
        };

        product.RaiseDomainEvent(new ProductCreated(
            product.Id, tenantId, businessUnitId, product.Name, DateTimeOffset.UtcNow));

        return product;
    }

    // ── Lifecycle ────────────────────────────────────────────────────────
    public void Activate()
    {
        if (IsActive) return;
        IsActive = true;
        RaiseDomainEvent(new ProductActivated(Id, TenantId, DateTimeOffset.UtcNow));
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        RaiseDomainEvent(new ProductDeactivated(Id, TenantId, DateTimeOffset.UtcNow));
    }

    // ── Pricing/discount governance (ADR-015 enforced again at handler level) ──
    public void UpdatePricingMethod(PricingMethod method)
    {
        if (!IsPricingMethodEditable)
            throw new PricingMethodNotEditableException(Id.Value);
        PricingMethod = method;
        RaiseDomainEvent(new ProductPricingMethodChanged(Id, TenantId, method, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Domain-level guard only — this is defence-in-depth. The authoritative
    /// check for whether the ACTING USER may invoke this at all happens in
    /// UpdateQuoteLineCommand's handler via ICurrentUserContext/JWT roles
    /// (ADR-015) — never trust a client-supplied identity here.
    /// </summary>
    public void ValidatePriceOverrideAllowed()
    {
        if (!IsPriceEditable)
            throw new PriceNotEditableException(Id.Value);
    }

    public bool IsDiscountAllowed(DiscountType type) => type switch
    {
        DiscountType.Standard => !IsNonDiscountable,
        DiscountType.Partner => !IsNonDiscountable && !IsNonPartnerDiscountable,
        DiscountType.Compound => !IsNonDiscountable && CompoundDiscountRate is not null,
        _ => false
    };

    public decimal GetDefaultQuantity() => DefaultQuantity;

    // ── Attribute management ────────────────────────────────────────────
    public ProductAttribute AddAttribute(
        string attributeName,
        ProductAttributeType attributeType,
        bool isPricingDimension = false,
        bool isRequired = false,
        string? defaultValue = null,
        string? allowedValues = null,
        int sortOrder = 0)
    {
        var attribute = ProductAttribute.Create(
            Id, attributeName, attributeType, isPricingDimension, isRequired,
            defaultValue, allowedValues, sortOrder);
        _attributes.Add(attribute);
        return attribute;
    }

    // ── Cost tier management (Cost Plus pricing method) ─────────────────
    public ProductCost AddCostTier(
        decimal minQuantity,
        decimal? maxQuantity,
        decimal unitCost,
        DateTimeOffset? effectiveFrom = null,
        DateTimeOffset? effectiveTo = null,
        int sortOrder = 0)
    {
        if (maxQuantity.HasValue && maxQuantity.Value <= minQuantity)
            throw new SalesDomainException(
                $"Cost tier MaxQuantity ({maxQuantity}) must be greater than MinQuantity ({minQuantity}).");

        var tier = ProductCost.Create(
            Id, minQuantity, maxQuantity, unitCost, effectiveFrom, effectiveTo, sortOrder);
        _costTiers.Add(tier);
        return tier;
    }

    // NOTE: CalculateBlockPrice / CalculatePercentOfTotal / CalculateCostPlus /
    // EvaluateAttributePricing are deliberately NOT implemented on Product.
    // Per the CPQ plan's own Session 2 scoping, that calculation logic lives
    // in the PricingEngine domain service, which reads Product's configuration
    // (this class, including CostTiers) as input rather than Product calling
    // out to it. Keeping pricing math off the aggregate avoids Product
    // depending on PricingEngine and keeps the aggregate's public surface to
    // genuine invariant-guarding behavior.
}

public sealed class ProductAttribute : Entity<ProductAttributeId>
{
    public ProductId ProductId { get; private set; } = null!;
    public string AttributeName { get; private set; } = null!;
    public ProductAttributeType AttributeType { get; private set; }
    public string? AttributeValue { get; private set; }
    public bool IsPricingDimension { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsRequired { get; private set; }
    public string? DefaultValue { get; private set; }
    public string? AllowedValues { get; private set; }

    private ProductAttribute() : base(ProductAttributeId.New()) { }

    internal static ProductAttribute Create(
        ProductId productId,
        string attributeName,
        ProductAttributeType attributeType,
        bool isPricingDimension,
        bool isRequired,
        string? defaultValue,
        string? allowedValues,
        int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(attributeName))
            throw new SalesDomainException("Attribute name is required.");

        return new ProductAttribute
        {
            ProductId = productId,
            AttributeName = attributeName.Trim(),
            AttributeType = attributeType,
            IsPricingDimension = isPricingDimension,
            IsRequired = isRequired,
            DefaultValue = defaultValue,
            AllowedValues = allowedValues,
            SortOrder = sortOrder,
            AttributeValue = defaultValue
        };
    }

    public void UpdateValue(string? newValue)
    {
        if (AttributeType == ProductAttributeType.SelectList
            && !string.IsNullOrEmpty(newValue)
            && !string.IsNullOrEmpty(AllowedValues))
        {
            var allowed = AllowedValues.Split(',', StringSplitOptions.TrimEntries);
            if (!allowed.Contains(newValue))
                throw new SalesDomainException(
                    $"'{newValue}' is not an allowed value for attribute '{AttributeName}'. " +
                    $"Allowed: {AllowedValues}");
        }
        AttributeValue = newValue;
    }

    public void MarkAsPricingDimension() => IsPricingDimension = true;

    public void SetAllowedValues(IEnumerable<string> values)
    {
        var list = values.Select(v => v.Trim()).Where(v => v.Length > 0).ToArray();
        if (list.Length == 0)
            throw new SalesDomainException("At least one allowed value is required.");
        AllowedValues = string.Join(',', list);
    }
}

/// <summary>
/// One tier of a Cost Plus pricing schedule for a Product — e.g. "1-10 units
/// cost $50/unit, 11+ cost $40/unit". Child entity, not its own aggregate:
/// always loaded/saved through Product, same pattern as ProductAttribute.
/// Pure data holder — actual markup calculation is PricingEngine's job
/// (Session 2), not this entity's.
/// </summary>
public sealed class ProductCost : Entity<ProductCostId>
{
    public ProductId ProductId { get; private set; } = null!;
    public decimal MinQuantity { get; private set; }
    public decimal? MaxQuantity { get; private set; }
    public decimal UnitCost { get; private set; }
    public DateTimeOffset? EffectiveFrom { get; private set; }
    public DateTimeOffset? EffectiveTo { get; private set; }
    public int SortOrder { get; private set; }

    private ProductCost() : base(ProductCostId.New()) { }

    internal static ProductCost Create(
        ProductId productId,
        decimal minQuantity,
        decimal? maxQuantity,
        decimal unitCost,
        DateTimeOffset? effectiveFrom,
        DateTimeOffset? effectiveTo,
        int sortOrder)
    {
        if (minQuantity < 0)
            throw new SalesDomainException("Cost tier MinQuantity cannot be negative.");
        if (unitCost < 0)
            throw new SalesDomainException("Cost tier UnitCost cannot be negative.");

        return new ProductCost
        {
            ProductId = productId,
            MinQuantity = minQuantity,
            MaxQuantity = maxQuantity,
            UnitCost = unitCost,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            SortOrder = sortOrder
        };
    }

    /// <summary>
    /// Pure eligibility check — does this tier apply to the given quantity/date?
    /// Not a price calculation (PricingEngine's job) — just an invariant query.
    /// </summary>
    public bool AppliesTo(decimal quantity, DateTimeOffset asOf)
    {
        if (quantity < MinQuantity) return false;
        if (MaxQuantity.HasValue && quantity > MaxQuantity.Value) return false;
        if (EffectiveFrom.HasValue && asOf < EffectiveFrom.Value) return false;
        if (EffectiveTo.HasValue && asOf > EffectiveTo.Value) return false;
        return true;
    }
}