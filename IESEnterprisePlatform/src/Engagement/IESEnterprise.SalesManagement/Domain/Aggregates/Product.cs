using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

// NEW — placed here rather than a dedicated enums file because I don't have
// visibility into SalesManagement's ValueObjects/Enums file to append to
// safely (same lesson as the ApiClient.cs shadow-DTO bug: don't guess-edit a
// file you haven't seen). Move this into wherever PricingMethod/ChargeType/
// etc. actually live if that file exists — purely a file-location cleanup,
// no behavior change.
public enum ProductLifecycleStatus
{
    Draft,
    Active,
    Deprecated,
    Retired
}

public sealed class Product : AggregateRoot<ProductId>
{
    // ── Identity & scope ────────────────────────────────────────────────────
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }   // Required — decision: Products are BU-linked

    // ── 1.2 Core Identity & Basic Information ──────────────────────────────
    public string Name { get; private set; } = null!;
    public bool IsActive { get; private set; }
    // NEW — richer state machine layered on top of IsActive. IsActive is kept
    // in sync as a derived value on every transition (see TransitionLifecycle
    // below) specifically so every existing query/grid that filters on
    // IsActive keeps working unmodified. Defaults to Active at Create() to
    // preserve today's behavior (products are usable immediately on
    // creation) — a genuine Draft-first workflow would need Create() itself
    // to accept a starting status, which I have NOT changed, since that's a
    // real behavior change to existing callers, not an additive one.
    public ProductLifecycleStatus LifecycleStatus { get; private set; }
    public string? ProductCode { get; private set; }
    public Guid? PictureAssetId { get; private set; }
    public ProductFamilyId? ProductFamilyId { get; private set; }
    // NEW — tenant-global hierarchical category (see ProductCategory.cs).
    // Nullable/optional, same rationale as ProductFamilyId being optional.
    public ProductCategoryId? ProductCategoryId { get; private set; }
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

    // ── 1.7 Catalog Display (Session 1 follow-up) ───────────────────────────
    /// <summary>Unit of measure shown on the catalog/detail screen, e.g. "Each", "Hour", "License".</summary>
    public string UnitOfMeasure { get; private set; } = null!;
    /// <summary>Warranty term in months. Null = no warranty tracked for this product.</summary>
    public int? WarrantyMonths { get; private set; }

    public bool IsBundle { get; private set; }

    // ── 1.8 Audit (Session 1 follow-up) ─────────────────────────────────────
    /// <summary>Optimistic-ish revision counter, incremented on every UpdateDetails call. Not used for EF concurrency tokens — purely a display/audit counter.</summary>
    public int Version { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid? LastModifiedByUserId { get; private set; }
    public DateTimeOffset? LastModifiedAt { get; private set; }

    // Additive alongside the existing UnitOfMeasure string
    public UnitOfMeasureId? UnitOfMeasureId { get; private set; }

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
        Guid createdByUserId,
        string unitOfMeasure = "Each",
        int? warrantyMonths = null,
        string? productCode = null,
        Guid? pictureAssetId = null,
        ProductFamilyId? productFamilyId = null,
        ProductCategoryId? productCategoryId = null,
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
        string? taxCode = null,
         UnitOfMeasureId? unitOfMeasureId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new SalesDomainException("Product name is required.");
        if (string.IsNullOrWhiteSpace(unitOfMeasure))
            throw new SalesDomainException("Product UnitOfMeasure is required.");
        if (warrantyMonths is < 0)
            throw new SalesDomainException("WarrantyMonths cannot be negative.");
        if (createdByUserId == Guid.Empty)
            throw new SalesDomainException("CreatedByUserId is required — resolve from ICurrentUserContext, never pass Guid.Empty.");

        var now = DateTimeOffset.UtcNow;
        var product = new Product
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            Name = name.Trim(),
            IsActive = true,
            IsBundle = false,
            UnitOfMeasure = unitOfMeasure.Trim(),
            WarrantyMonths = warrantyMonths,
            Version = 1,
            CreatedByUserId = createdByUserId,
            CreatedAt = now,
            LastModifiedByUserId = null,
            LastModifiedAt = null,
            ProductCode = string.IsNullOrWhiteSpace(productCode) ? null : productCode.Trim(),
            PictureAssetId = pictureAssetId,
            ProductFamilyId = productFamilyId,
            ProductCategoryId = productCategoryId,
            UnitOfMeasureId = unitOfMeasureId,
            LifecycleStatus = ProductLifecycleStatus.Active,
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
    /// <summary>
    /// Set once a ProductBundle is created for this product
    /// (CreateProductBundleHandler). Persisted denormalization of "does a
    /// ProductBundle row exist with this as ParentProductId" — previously
    /// computed per-query via raw SQL (Session 1); promoted to a real column
    /// so the ListProducts* handlers no longer need the extra round-trip.
    /// No domain event — informational flag, not a lifecycle transition.
    /// </summary>
    public void MarkAsBundle() => IsBundle = true;
    /// <summary>
    /// NEW — the multi-state lifecycle machine. Deliberately independent of
    /// Activate()/Deactivate() above rather than rewritten to share code with
    /// them — those two methods are simple, already-shipped, and used
    /// elsewhere; changing their internals to route through here risks
    /// behavior nobody asked to touch. The one connection point is IsActive,
    /// which this method keeps in sync so grids filtering IsActive == true
    /// don't need to know LifecycleStatus exists at all.
    ///
    /// KNOWN GAP, called out rather than hidden: if something calls the OLD
    /// Deactivate() directly while LifecycleStatus is "Active", IsActive
    /// becomes false but LifecycleStatus stays "Active" — the UI would show
    /// a contradictory state (Active badge, but filtered out of active-only
    /// lists). Decide whether Activate()/Deactivate() should be deprecated
    /// in favor of this method exclusively; I have not made that call for you.
    /// </summary>
    public void TransitionLifecycle(ProductLifecycleStatus next)
    {
        var allowed = LifecycleStatus switch
        {
            ProductLifecycleStatus.Draft => next == ProductLifecycleStatus.Active,
            ProductLifecycleStatus.Active => next is ProductLifecycleStatus.Deprecated or ProductLifecycleStatus.Retired,
            ProductLifecycleStatus.Deprecated => next is ProductLifecycleStatus.Active or ProductLifecycleStatus.Retired,
            ProductLifecycleStatus.Retired => false,
            _ => false
        };

        if (!allowed)
            throw new SalesDomainException(
                $"Cannot transition product '{Id.Value}' from {LifecycleStatus} to {next}.");

        LifecycleStatus = next;
        IsActive = next == ProductLifecycleStatus.Active;

        RaiseDomainEvent(new ProductLifecycleTransitioned(Id, TenantId, next, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// General-purpose edit for the fields a "Edit Product" screen would
    /// reasonably expose. Scope note (explicit, not silent): this covers the
    /// core catalog/display fields plus the two governance-guarded fields
    /// most commonly revised post-creation (PricingMethod, DefaultQuantity).
    /// The ~20 remaining niche pricing/discount/billing configuration fields
    /// (PercentOfTotal*, Asset*, Subscription*, Discount*, Billing*) are
    /// intentionally NOT included here — they were set once at creation via
    /// the CPQ configuration wizard and have no confirmed edit-after-create
    /// use case yet. Add them individually, with their own guard checks, the
    /// day an actual screen needs to change one — don't build a 30-field mega
    /// form for edits nobody has asked for.
    /// </summary>
    public void UpdateDetails(
        string name,
        string? productCode,
        ProductFamilyId? productFamilyId,
        CurrencyCode currencyCode,
        string unitOfMeasure,
        int? warrantyMonths,
        Guid modifiedByUserId,
        PricingMethod? pricingMethod = null,
        decimal? defaultQuantity = null,
        ProductCategoryId? productCategoryId = null,
        UnitOfMeasureId? unitOfMeasureId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new SalesDomainException("Product name is required.");
        if (string.IsNullOrWhiteSpace(unitOfMeasure))
            throw new SalesDomainException("Product UnitOfMeasure is required.");
        if (unitOfMeasureId == null)
            throw new SalesDomainException("Product UnitOfMeasureId is required.");
        if (warrantyMonths is < 0)
            throw new SalesDomainException("WarrantyMonths cannot be negative.");
        if (modifiedByUserId == Guid.Empty)
            throw new SalesDomainException("ModifiedByUserId is required — resolve from ICurrentUserContext.");

        Name = name.Trim();
        ProductCode = string.IsNullOrWhiteSpace(productCode) ? null : productCode.Trim();
        ProductFamilyId = productFamilyId;
        CurrencyCode = currencyCode;
        UnitOfMeasure = unitOfMeasure.Trim();
        WarrantyMonths = warrantyMonths;
        ProductFamilyId = productFamilyId;
        ProductCategoryId = productCategoryId;
        UnitOfMeasureId = unitOfMeasureId;
        CurrencyCode = currencyCode;

        // Guarded fields: only applied if the corresponding *Editable flag
        // allows it — same discipline as the standalone UpdatePricingMethod
        // below (ADR-015). Silently ignored (not thrown) if the caller sent
        // a value but editing isn't allowed, so a generic "save all" form
        // doesn't hard-fail on fields it happens to also be holding.
        if (pricingMethod.HasValue && IsPricingMethodEditable)
            PricingMethod = pricingMethod.Value;
        if (defaultQuantity.HasValue && IsQuantityEditable)
            DefaultQuantity = defaultQuantity.Value;

        Version++;
        LastModifiedByUserId = modifiedByUserId;
        LastModifiedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new ProductUpdated(Id, TenantId, Name, Version, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Deep-ish clone of this product's own header fields, Attributes, and
    /// CostTiers into a brand-new Product with a new Id. Deliberately does
    /// NOT touch ProductBundle — that's a separate aggregate root by design
    /// (see ProductBundle.cs) and must be cloned independently, through its
    /// own repository, by the calling handler (CloneProductCommand) — never
    /// reached into from here.
    /// </summary>
    public static Product CloneFrom(Product source, Guid createdByUserId, string? newName = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        var clone = Create(
            source.TenantId, source.BusinessUnitId,
            newName ?? $"{source.Name} (Copy)",
            source.CurrencyCode, createdByUserId,
            source.UnitOfMeasure, source.WarrantyMonths,
            productCode: null, // ProductCode is unique per BU — never copy verbatim, force the user to set a new one
            pictureAssetId: source.PictureAssetId,
            productFamilyId: source.ProductFamilyId,
            productCategoryId: source.ProductCategoryId,
            unitOfMeasureId: source.UnitOfMeasureId,
            hardwareTypeId: source.HardwareTypeId,
            cpuSpecificationId: source.CpuSpecificationId,
            regionId: source.RegionId,
            isQuantityEditable: source.IsQuantityEditable,
            quantityScale: source.QuantityScale,
            defaultQuantity: source.DefaultQuantity,
            batchQuantity: source.BatchQuantity,
            pricingMethod: source.PricingMethod,
            isPricingMethodEditable: source.IsPricingMethodEditable,
            isPriceEditable: source.IsPriceEditable,
            subscriptionPricingType: source.SubscriptionPricingType,
            subscriptionTermMonths: source.SubscriptionTermMonths,
            defaultPricingTableId: source.DefaultPricingTableId,
            blockPricingDimension: source.BlockPricingDimension,
            isCostEditable: source.IsCostEditable,
            costScheduleId: source.CostScheduleId,
            isOptional: source.IsOptional,
            isPriceHiddenInSearch: source.IsPriceHiddenInSearch,
            percentOfTotalRate: source.PercentOfTotalRate,
            percentOfTotalBase: source.PercentOfTotalBase,
            percentOfTotalCategory: source.PercentOfTotalCategory,
            percentOfTotalConstraint: source.PercentOfTotalConstraint,
            percentOfTotalTargetId: source.PercentOfTotalTargetId,
            isIncludedInPercentOfTotal: source.IsIncludedInPercentOfTotal,
            excludedFromPercentOfTotalCategory: source.ExcludedFromPercentOfTotalCategory,
            isNonDiscountable: source.IsNonDiscountable,
            isNonPartnerDiscountable: source.IsNonPartnerDiscountable,
            discountScheduleId: source.DiscountScheduleId,
            discountCategory: source.DiscountCategory,
            termDiscountScheduleId: source.TermDiscountScheduleId,
            compoundDiscountRate: source.CompoundDiscountRate,
            termDiscountLevel: source.TermDiscountLevel,
            isExcludedFromOpportunity: source.IsExcludedFromOpportunity,
            isHidden: source.IsHidden,
            generatesContractedPrice: source.GeneratesContractedPrice,
            assetConversionBehavior: source.AssetConversionBehavior,
            assetAmendmentBehavior: source.AssetAmendmentBehavior,
            subscriptionType: source.SubscriptionType,
            chargeType: source.ChargeType,
            isTaxable: source.IsTaxable,
            billingType: source.BillingType,
            taxCode: source.TaxCode);

        foreach (var attr in source.Attributes)
        {
            var newAttr = clone.AddAttribute(
                attr.AttributeName, attr.AttributeType, attr.IsPricingDimension,
                attr.IsRequired, attr.DefaultValue, attr.AllowedValues, attr.SortOrder);
            // AttributeValue isn't a Create()/AddAttribute() param — it's set
            // post-creation via UpdateValue (see ProductAttribute below).
            if (attr.AttributeValue is not null)
                newAttr.UpdateValue(attr.AttributeValue);
        }

        foreach (var cost in source.CostTiers)
            clone.AddCostTier(
                cost.MinQuantity, cost.MaxQuantity, cost.UnitCost,
                cost.EffectiveFrom, cost.EffectiveTo, cost.SortOrder);

        return clone;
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