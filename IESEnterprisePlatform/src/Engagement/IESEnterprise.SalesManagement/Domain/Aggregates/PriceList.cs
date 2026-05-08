using IESEnterprise.Platform.SharedKernel;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

public sealed class PriceListItem : Entity<Guid>
{
    public string ProductCode { get; private set; }
    public string Description { get; private set; }
    public decimal UnitPrice { get; private set; }
    public string CurrencyCode { get; private set; }

    private PriceListItem() : base(Guid.Empty) { ProductCode = string.Empty; Description = string.Empty; CurrencyCode = string.Empty; }

    internal PriceListItem(Guid id, string productCode, string description, decimal unitPrice, string currencyCode)
        : base(id)
    {
        if (string.IsNullOrWhiteSpace(productCode))
            throw new ArgumentException("ProductCode is required.", nameof(productCode));
        if (unitPrice < 0)
            throw new ArgumentException("UnitPrice cannot be negative.", nameof(unitPrice));

        ProductCode = productCode.Trim().ToUpperInvariant();
        Description = description.Trim();
        UnitPrice = unitPrice;
        CurrencyCode = currencyCode.Trim().ToUpperInvariant();
    }
}

public sealed class PriceList : AggregateRoot<PriceListId>
{
    private readonly List<PriceListItem> _items = [];

    public string TenantId { get; private set; }       // tenant slug — partition key
    public string Name { get; private set; }
    public int Version { get; private set; }
    public DateOnly EffectiveFrom { get; private set; }
    public DateOnly? EffectiveTo { get; private set; }
    public bool IsActive { get; private set; }
    public Guid BusinessUnitId { get; private set; }
    public IReadOnlyList<PriceListItem> Items => _items.AsReadOnly();

    private PriceList() : base(new PriceListId(Guid.Empty)) { Name = string.Empty; TenantId = string.Empty; }

    public static PriceList Create(
        string tenantId,
        string name,
        Guid businessUnitId,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo = null)
    {
        if (string.IsNullOrWhiteSpace(tenantId))
            throw new ArgumentException("TenantId is required.", nameof(tenantId));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("PriceList name is required.", nameof(name));
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));
        if (effectiveTo.HasValue && effectiveTo <= effectiveFrom)
            throw new SalesDomainException("EffectiveTo must be after EffectiveFrom.");

        var priceList = new PriceList
        {
            Id = PriceListId.New(),
            TenantId = tenantId,
            Name = name.Trim(),
            BusinessUnitId = businessUnitId,
            Version = 1,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            IsActive = true
        };

        priceList.RaiseDomainEvent(new PriceListCreated(priceList.Id, priceList.Name, businessUnitId));
        return priceList;
    }

    public void AddItem(string productCode, string description, decimal unitPrice, string currencyCode)
    {
        if (_items.Any(i => i.ProductCode == productCode.Trim().ToUpperInvariant()))
            throw new SalesDomainException($"Product code '{productCode}' already exists in this price list.");
        _items.Add(new PriceListItem(Guid.NewGuid(), productCode, description, unitPrice, currencyCode));
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        EffectiveTo = DateOnly.FromDateTime(DateTime.UtcNow);
    }
}
