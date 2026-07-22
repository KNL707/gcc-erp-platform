using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// One volume tier within a DiscountSchedule — "10+ units get 5% off,
/// 50+ units get 10% off". Distinct from ProductCost (which is cost basis,
/// not a sell-side discount) and distinct from Block pricing (which is a
/// full price replacement per tier, not a percentage taken off list price).
/// </summary>
public sealed class DiscountScheduleTier : Entity<DiscountScheduleTierId>
{
    public decimal MinQuantity { get; private set; }
    public decimal? MaxQuantity { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public int SortOrder { get; private set; }

    private DiscountScheduleTier() : base(DiscountScheduleTierId.New()) { }

    internal static DiscountScheduleTier Create(
        decimal minQuantity, decimal? maxQuantity, decimal discountPercent, int sortOrder)
    {
        if (minQuantity < 0)
            throw new SalesDomainException("DiscountScheduleTier MinQuantity cannot be negative.");
        if (maxQuantity.HasValue && maxQuantity.Value <= minQuantity)
            throw new SalesDomainException(
                $"DiscountScheduleTier MaxQuantity ({maxQuantity}) must exceed MinQuantity ({minQuantity}).");
        if (discountPercent is < 0 or > 100)
            throw new SalesDomainException("DiscountScheduleTier DiscountPercent must be between 0 and 100.");

        return new DiscountScheduleTier
        {
            MinQuantity = minQuantity,
            MaxQuantity = maxQuantity,
            DiscountPercent = discountPercent,
            SortOrder = sortOrder
        };
    }

    public bool AppliesTo(decimal quantity)
    {
        if (quantity < MinQuantity) return false;
        if (MaxQuantity.HasValue && quantity > MaxQuantity.Value) return false;
        return true;
    }
}

/// <summary>
/// A named set of volume discount tiers, optionally time-bound
/// (EffectiveFrom/EffectiveTo), applicable tenant-wide or to a specific BU
/// (nullable BusinessUnitId per Session 0).
///
/// Relationship to PriceRule (this same session): a DiscountSchedule is a
/// reusable TIER TABLE (volume -> %); a PriceRule is a CONDITION -> single
/// discount%. A PriceRule's action can optionally reference a
/// DiscountScheduleId instead of a flat DiscountPercent, letting a condition
/// ("Account.Industry = Healthcare") route to a whole tier table rather than
/// one fixed number. Modeled as an optional link on PriceRule would be a
/// breaking change to what Session 3 already needs — deferred as a
/// forward-compat note here rather than added now; PriceRule.DiscountPercent
/// stays a flat value for this session.
///
/// Invariants:
/// - Tiers cannot overlap (validated on AddTier)
/// - EffectiveTo must be after EffectiveFrom when both provided
/// </summary>
public sealed class DiscountSchedule : AggregateRoot<DiscountScheduleId>
{
    private readonly List<DiscountScheduleTier> _tiers = [];

    public TenantId TenantId { get; private set; } = null!;
    public Guid? BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public DateTimeOffset? EffectiveFrom { get; private set; }
    public DateTimeOffset? EffectiveTo { get; private set; }
    public IReadOnlyList<DiscountScheduleTier> Tiers => _tiers.AsReadOnly();

    private DiscountSchedule() : base(DiscountScheduleId.New()) { }

    public static DiscountSchedule Create(
        TenantId tenantId,
        string name,
        Guid? businessUnitId = null,
        DateTimeOffset? effectiveFrom = null,
        DateTimeOffset? effectiveTo = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new SalesDomainException("DiscountSchedule name is required.");
        if (businessUnitId is Guid buId && buId == Guid.Empty)
            throw new SalesDomainException(
                "BusinessUnitId, when provided, cannot be an empty Guid. Pass null for tenant-wide.");
        if (effectiveFrom.HasValue && effectiveTo.HasValue && effectiveTo.Value <= effectiveFrom.Value)
            throw new SalesDomainException("EffectiveTo must be after EffectiveFrom.");

        var schedule = new DiscountSchedule
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            Name = name.Trim(),
            IsActive = true,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo
        };

        schedule.RaiseDomainEvent(new DiscountScheduleCreated(
            schedule.Id.Value, tenantId.Value, businessUnitId, schedule.Name, DateTimeOffset.UtcNow));

        return schedule;
    }

    public DiscountScheduleTier AddTier(decimal minQuantity, decimal? maxQuantity, decimal discountPercent)
    {
        var overlapping = _tiers.Any(t =>
            minQuantity < (t.MaxQuantity ?? decimal.MaxValue) &&
            (maxQuantity ?? decimal.MaxValue) > t.MinQuantity);

        if (overlapping)
            throw new SalesDomainException(
                $"Tier range [{minQuantity}, {maxQuantity?.ToString() ?? "∞"}) overlaps an existing tier " +
                $"on schedule '{Id.Value}'.");

        var tier = DiscountScheduleTier.Create(minQuantity, maxQuantity, discountPercent, _tiers.Count);
        _tiers.Add(tier);
        return tier;
    }

    public bool IsEffectiveAt(DateTimeOffset asOf)
    {
        if (EffectiveFrom.HasValue && asOf < EffectiveFrom.Value) return false;
        if (EffectiveTo.HasValue && asOf > EffectiveTo.Value) return false;
        return true;
    }

    /// <summary>
    /// Finds the tier applicable to a given quantity, or null if none matches
    /// or the schedule isn't currently effective. Pure query — no discount
    /// math beyond returning the tier; PricingEngine applies the percentage.
    /// </summary>
    public DiscountScheduleTier? FindTierFor(decimal quantity, DateTimeOffset asOf)
    {
        if (!IsActive || !IsEffectiveAt(asOf)) return null;
        return _tiers.FirstOrDefault(t => t.AppliesTo(quantity));
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        RaiseDomainEvent(new DiscountScheduleDeactivated(Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }
}