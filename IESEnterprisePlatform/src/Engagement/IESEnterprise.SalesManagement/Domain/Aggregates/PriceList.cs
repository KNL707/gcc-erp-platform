using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// A single priced product/service entry within a PriceList.
/// </summary>
public sealed class PriceListItem : Entity<Guid>
{
    public string ProductCode { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public decimal UnitPrice { get; private set; }
    public string CurrencyCode { get; private set; } = null!;

    // EF Core constructor
    private PriceListItem() : base(Guid.NewGuid()) { }

    internal PriceListItem(
        Guid id, string productCode, string description,
        decimal unitPrice, string currencyCode) : base(id)
    {
        if (string.IsNullOrWhiteSpace(productCode))
            throw new ArgumentException("ProductCode is required.", nameof(productCode));
        if (unitPrice < 0)
            throw new ArgumentException("UnitPrice cannot be negative.", nameof(unitPrice));
        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("CurrencyCode is required.", nameof(currencyCode));

        ProductCode  = productCode.Trim().ToUpperInvariant();
        Description  = description.Trim();
        UnitPrice    = unitPrice;
        CurrencyCode = currencyCode.Trim().ToUpperInvariant();
    }
}

/// <summary>
/// A versioned catalogue of prices used when building Quotes.
///
/// Invariants:
/// - ProductCode is unique within a PriceList
/// - EffectiveTo must be after EffectiveFrom when provided
/// - Items cannot be added to an inactive PriceList
/// </summary>
public sealed class PriceList : AggregateRoot<PriceListId>
{
    private readonly List<PriceListItem> _items = [];

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public int Version { get; private set; }
    public DateOnly EffectiveFrom { get; private set; }
    public DateOnly? EffectiveTo { get; private set; }
    public bool IsActive { get; private set; }
    public IReadOnlyList<PriceListItem> Items => _items.AsReadOnly();

    // EF Core constructor
    private PriceList() : base(new PriceListId(Guid.NewGuid())) { }

    private PriceList(
        PriceListId id,
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo) : base(id)
    {
        TenantId       = tenantId;
        BusinessUnitId = businessUnitId;
        Name           = name;
        Version        = 1;
        EffectiveFrom  = effectiveFrom;
        EffectiveTo    = effectiveTo;
        IsActive       = true;
    }

    public static PriceList Create(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("PriceList name is required.", nameof(name));
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));
        if (effectiveTo.HasValue && effectiveTo.Value <= effectiveFrom)
            throw new SalesDomainException("EffectiveTo must be after EffectiveFrom.");

        var priceList = new PriceList(
            PriceListId.New(), tenantId, businessUnitId,
            name.Trim(), effectiveFrom, effectiveTo);

        priceList.RaiseDomainEvent(new PriceListCreated(
            priceList.Id.Value, tenantId.Value, businessUnitId,
            priceList.Name, DateTimeOffset.UtcNow));

        return priceList;
    }

    public void AddItem(string productCode, string description, decimal unitPrice, string currencyCode)
    {
        if (!IsActive)
            throw new SalesDomainException("Cannot add items to an inactive PriceList.");
        if (_items.Any(i => i.ProductCode == productCode.Trim().ToUpperInvariant()))
            throw new SalesDomainException(
                $"Product code '{productCode}' already exists in this price list.");

        _items.Add(new PriceListItem(Guid.NewGuid(), productCode, description, unitPrice, currencyCode));
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive    = false;
        EffectiveTo = DateOnly.FromDateTime(DateTime.UtcNow);
    }
}
