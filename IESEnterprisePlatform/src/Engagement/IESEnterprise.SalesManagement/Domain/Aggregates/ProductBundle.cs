using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// Groups a parent Product with a set of component Products, for bundle
/// configurator scenarios (e.g. "Server Bundle" = 1x chassis + 2x drive +
/// 1x support plan). Its own aggregate root, separate from Product, per the
/// original CPQ plan's explicit call-out — a bundle is a composition of
/// existing products, not a property of any single one of them.
///
/// BU-scoped like Product (same rationale: bundles are BU-specific catalog
/// compositions, not tenant-global).
/// </summary>
public sealed class ProductBundle : AggregateRoot<ProductBundleId>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public ProductId ParentProductId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public RollUpPricingBehavior RollUpPricingBehavior { get; private set; }

    private readonly List<ProductBundleComponent> _components = [];
    public IReadOnlyList<ProductBundleComponent> Components => _components.AsReadOnly();

    private ProductBundle() : base(ProductBundleId.New()) { }

    public static ProductBundle Create(
        TenantId tenantId,
        Guid businessUnitId,
        ProductId parentProductId,
        string name,
        RollUpPricingBehavior rollUpPricingBehavior = RollUpPricingBehavior.Sum)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new SalesDomainException("Product bundle name is required.");

        var bundle = new ProductBundle
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            ParentProductId = parentProductId,
            Name = name.Trim(),
            IsActive = true,
            RollUpPricingBehavior = rollUpPricingBehavior
        };

        bundle.RaiseDomainEvent(new ProductBundleCreated(
            bundle.Id, tenantId, businessUnitId, parentProductId, bundle.Name, DateTimeOffset.UtcNow));

        return bundle;
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        RaiseDomainEvent(new ProductBundleDeactivated(Id, TenantId, DateTimeOffset.UtcNow));
    }

    public ProductBundleComponent AddComponent(
        ProductId componentProductId,
        decimal defaultQuantity = 1.0m,
        decimal? minQuantity = null,
        decimal? maxQuantity = null,
        bool isRequired = true,
        bool isPriceRolledUp = true,
        int sortOrder = 0)
    {
        if (componentProductId == ParentProductId)
            throw new SalesDomainException("A bundle cannot include its own parent product as a component.");

        if (_components.Any(c => c.ComponentProductId == componentProductId))
            throw new SalesDomainException(
                $"Product {componentProductId.Value} is already a component of this bundle.");

        var component = ProductBundleComponent.Create(
            Id, componentProductId, defaultQuantity, minQuantity, maxQuantity,
            isRequired, isPriceRolledUp, sortOrder);

        _components.Add(component);
        RaiseDomainEvent(new ProductBundleComponentAdded(
            Id, TenantId, componentProductId, DateTimeOffset.UtcNow));

        return component;
    }

    public void RemoveComponent(ProductBundleComponentId componentId)
    {
        var component = _components.FirstOrDefault(c => c.Id == componentId)
            ?? throw new SalesDomainException(
                $"Bundle component {componentId.Value} was not found on bundle {Id.Value}.");

        if (component.IsRequired && _components.Count(c => c.IsRequired) == 1)
            throw new SalesDomainException(
                "Cannot remove the last required component from a bundle. " +
                "Add a replacement required component first, or deactivate the bundle instead.");

        _components.Remove(component);
    }
}

public sealed class ProductBundleComponent : Entity<ProductBundleComponentId>
{
    public ProductBundleId ProductBundleId { get; private set; } = null!;
    public ProductId ComponentProductId { get; private set; } = null!;
    public decimal DefaultQuantity { get; private set; }
    public decimal? MinQuantity { get; private set; }
    public decimal? MaxQuantity { get; private set; }
    public bool IsRequired { get; private set; }
    public bool IsPriceRolledUp { get; private set; }
    public int SortOrder { get; private set; }

    private ProductBundleComponent() : base(ProductBundleComponentId.New()) { }

    internal static ProductBundleComponent Create(
        ProductBundleId bundleId,
        ProductId componentProductId,
        decimal defaultQuantity,
        decimal? minQuantity,
        decimal? maxQuantity,
        bool isRequired,
        bool isPriceRolledUp,
        int sortOrder)
    {
        if (defaultQuantity <= 0)
            throw new SalesDomainException("Bundle component DefaultQuantity must be positive.");
        if (minQuantity.HasValue && maxQuantity.HasValue && minQuantity.Value > maxQuantity.Value)
            throw new SalesDomainException("Bundle component MinQuantity cannot exceed MaxQuantity.");

        return new ProductBundleComponent
        {
            ProductBundleId = bundleId,
            ComponentProductId = componentProductId,
            DefaultQuantity = defaultQuantity,
            MinQuantity = minQuantity,
            MaxQuantity = maxQuantity,
            IsRequired = isRequired,
            IsPriceRolledUp = isPriceRolledUp,
            SortOrder = sortOrder
        };
    }

    public void UpdateQuantityConstraints(decimal defaultQuantity, decimal? minQuantity, decimal? maxQuantity)
    {
        if (defaultQuantity <= 0)
            throw new SalesDomainException("Bundle component DefaultQuantity must be positive.");
        if (minQuantity.HasValue && maxQuantity.HasValue && minQuantity.Value > maxQuantity.Value)
            throw new SalesDomainException("Bundle component MinQuantity cannot exceed MaxQuantity.");

        DefaultQuantity = defaultQuantity;
        MinQuantity = minQuantity;
        MaxQuantity = maxQuantity;
    }
}