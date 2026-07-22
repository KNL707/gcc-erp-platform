using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// A single priced catalog entry within a PriceBook, linking a Product to a
/// base/list UnitPrice in a given currency.
///
/// Deliberately thin: PricingMethod, block tiers, PercentOfTotal config, and
/// Cost Plus tiers all live on the linked Product (see Product.cs) — NOT
/// duplicated here. PriceBookEntry.UnitPrice is the "list price" base that
/// every other PricingMethod strategy builds on top of (Session 2's
/// PricingEngine reads Product.PricingMethod to decide how, then uses this
/// UnitPrice as its starting point for List/Block/PercentOfTotal/CostPlus
/// calculations).
///
/// Renamed from PriceListItem (Session 1.5) — full rename confirmed safe:
/// PriceList/PriceListItem and the SalesPriceList.razor screen that called
/// them were both confirmed non-functional/no-op prior to this change.
/// </summary>
public sealed class PriceBookEntry : Entity<PriceBookEntryId>
{
    public ProductId ProductId { get; private set; } = null!;
    public decimal UnitPrice { get; private set; }
    public CurrencyCode CurrencyCode { get; private set; } = null!;

    // EF Core constructor
    private PriceBookEntry() : base(PriceBookEntryId.New()) { }

    internal PriceBookEntry(
        PriceBookEntryId id, ProductId productId,
        decimal unitPrice, CurrencyCode currencyCode) : base(id)
    {
        if (unitPrice < 0)
            throw new ArgumentException("UnitPrice cannot be negative.", nameof(unitPrice));

        ProductId = productId ?? throw new ArgumentNullException(nameof(productId));
        UnitPrice = unitPrice;
        CurrencyCode = currencyCode ?? throw new ArgumentNullException(nameof(currencyCode));
    }

    internal void UpdatePrice(decimal unitPrice, CurrencyCode currencyCode)
    {
        if (unitPrice < 0)
            throw new ArgumentException("UnitPrice cannot be negative.", nameof(unitPrice));

        UnitPrice = unitPrice;
        CurrencyCode = currencyCode ?? throw new ArgumentNullException(nameof(currencyCode));
    }
}

/// <summary>
/// A versioned catalogue of base prices used when building Quotes/CPQ lines.
///
/// Renamed/evolved from PriceList (Session 1.5):
/// - BusinessUnitId is now NULLABLE — per the Session 0 scoping table, a
///   PriceBook may be tenant-wide ("Standard USD Price Book") or restricted
///   to specific business units. Null = tenant-wide.
/// - Entries are keyed by ProductId (FK into the new Product aggregate),
///   replacing the old flat ProductCode string.
///
/// Invariants:
/// - One entry per ProductId within a PriceBook
/// - EffectiveTo must be after EffectiveFrom when provided
/// - Entries cannot be added to an inactive PriceBook
/// </summary>
public sealed class PriceBook : AggregateRoot<PriceBookId>
{
    private readonly List<PriceBookEntry> _entries = [];

    public TenantId TenantId { get; private set; } = null!;

    /// <summary>
    /// Nullable — null means tenant-wide (all business units). Non-null
    /// restricts this PriceBook to a single business unit. See Session 0's
    /// TenantId/BusinessUnitId scoping table.
    /// </summary>
    public Guid? BusinessUnitId { get; private set; }

    public string Name { get; private set; } = null!;
    public int Version { get; private set; }
    public DateOnly EffectiveFrom { get; private set; }
    public DateOnly? EffectiveTo { get; private set; }
    public bool IsActive { get; private set; }
    public IReadOnlyList<PriceBookEntry> Entries => _entries.AsReadOnly();

    // EF Core constructor
    private PriceBook() : base(new PriceBookId(Guid.NewGuid())) { }

    private PriceBook(
        PriceBookId id,
        TenantId tenantId,
        Guid? businessUnitId,
        string name,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        Name = name;
        Version = 1;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
        IsActive = true;
    }

    /// <summary>
    /// Creates a PriceBook. businessUnitId is OPTIONAL (null = tenant-wide) —
    /// this differs from the original PriceList.Create(), which required a
    /// non-empty BusinessUnitId. Confirmed intentional per Session 0's
    /// scoping decision; PriceList had no live callers to break.
    /// </summary>
    public static PriceBook Create(
        TenantId tenantId,
        string name,
        DateOnly effectiveFrom,
        Guid? businessUnitId = null,
        DateOnly? effectiveTo = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("PriceBook name is required.", nameof(name));
        if (businessUnitId is Guid buId && buId == Guid.Empty)
            throw new ArgumentException(
                "BusinessUnitId, when provided, cannot be an empty Guid. Pass null for tenant-wide.",
                nameof(businessUnitId));
        if (effectiveTo.HasValue && effectiveTo.Value <= effectiveFrom)
            throw new SalesDomainException("EffectiveTo must be after EffectiveFrom.");

        var priceBook = new PriceBook(
            PriceBookId.New(), tenantId, businessUnitId,
            name.Trim(), effectiveFrom, effectiveTo);

        priceBook.RaiseDomainEvent(new PriceBookCreated(
            priceBook.Id.Value, tenantId.Value, businessUnitId,
            priceBook.Name, DateTimeOffset.UtcNow));

        return priceBook;
    }

    public PriceBookEntry AddEntry(ProductId productId, decimal unitPrice, CurrencyCode currencyCode)
    {
        if (!IsActive)
            throw new SalesDomainException("Cannot add entries to an inactive PriceBook.");
        if (_entries.Any(e => e.ProductId == productId))
            throw new SalesDomainException(
                $"Product '{productId.Value}' already has an entry in this price book.");

        var entry = new PriceBookEntry(PriceBookEntryId.New(), productId, unitPrice, currencyCode);
        _entries.Add(entry);
        return entry;
    }

    public void UpdateEntryPrice(PriceBookEntryId entryId, decimal unitPrice, CurrencyCode currencyCode)
    {
        var entry = _entries.FirstOrDefault(e => e.Id == entryId)
            ?? throw new SalesDomainException(
                $"PriceBookEntry '{entryId.Value}' was not found in PriceBook '{Id.Value}'.");

        entry.UpdatePrice(unitPrice, currencyCode);
    }

    public void RemoveEntry(PriceBookEntryId entryId)
    {
        var entry = _entries.FirstOrDefault(e => e.Id == entryId)
            ?? throw new SalesDomainException(
                $"PriceBookEntry '{entryId.Value}' was not found in PriceBook '{Id.Value}'.");

        _entries.Remove(entry);
    }

    /// <summary>
    /// Looks up the base/list UnitPrice + Currency for a Product in this book.
    /// This is the entry point PricingEngine (Session 2) uses to get the
    /// starting price before applying Product.PricingMethod's strategy.
    /// </summary>
    public PriceBookEntry? FindEntryFor(ProductId productId) =>
        _entries.FirstOrDefault(e => e.ProductId == productId);

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        EffectiveTo = DateOnly.FromDateTime(DateTime.UtcNow);
    }
}