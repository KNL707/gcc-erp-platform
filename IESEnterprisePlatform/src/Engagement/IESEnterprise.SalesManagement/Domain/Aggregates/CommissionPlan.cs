using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// Versioned, effective-dated compensation schedule (ADR-023).
/// Snapshot plan version onto CommissionRecord at SalesOrderConfirmed.
/// </summary>
public sealed class CommissionPlan : AggregateRoot<CommissionPlanId>
{
    private readonly List<CommissionPlanTier> _tiers = [];

    public TenantId TenantId { get; private set; } = null!;
    public Guid? BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public int Version { get; private set; }
    public DateOnly EffectiveFrom { get; private set; }
    public DateOnly? EffectiveTo { get; private set; }
    public bool IsActive { get; private set; }
    public IReadOnlyList<CommissionPlanTier> Tiers => _tiers.AsReadOnly();

    private CommissionPlan() : base(CommissionPlanId.New()) { }

    private CommissionPlan(
        CommissionPlanId id,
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

    public static CommissionPlan Create(
        TenantId tenantId,
        string name,
        DateOnly effectiveFrom,
        Guid? businessUnitId = null,
        DateOnly? effectiveTo = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Plan name is required.", nameof(name));

        return new CommissionPlan(
            CommissionPlanId.New(), tenantId, businessUnitId,
            name.Trim(), effectiveFrom, effectiveTo);
    }

    public CommissionPlanTier AddTier(decimal minAttainmentPercent, decimal maxAttainmentPercent, decimal ratePercent)
    {
        if (!IsActive)
            throw new SalesDomainException("Cannot modify an inactive CommissionPlan.");
        if (minAttainmentPercent < 0 || maxAttainmentPercent < minAttainmentPercent)
            throw new SalesDomainException("Invalid attainment range.");
        if (ratePercent < 0 || ratePercent > 100)
            throw new SalesDomainException("Rate percent must be 0–100.");

        var tier = new CommissionPlanTier(Guid.NewGuid(), minAttainmentPercent, maxAttainmentPercent, ratePercent);
        _tiers.Add(tier);
        return tier;
    }

    /// <summary>First matching tier for attainment %; null if none.</summary>
    public CommissionPlanTier? ResolveTier(decimal attainmentPercent) =>
        _tiers.FirstOrDefault(t =>
            attainmentPercent >= t.MinAttainmentPercent &&
            attainmentPercent <= t.MaxAttainmentPercent);

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        EffectiveTo = DateOnly.FromDateTime(DateTime.UtcNow);
    }
}

public sealed class CommissionPlanTier : Entity<Guid>
{
    public decimal MinAttainmentPercent { get; private set; }
    public decimal MaxAttainmentPercent { get; private set; }
    public decimal RatePercent { get; private set; }

    private CommissionPlanTier() : base(Guid.NewGuid()) { }

    internal CommissionPlanTier(Guid id, decimal min, decimal max, decimal rate) : base(id)
    {
        MinAttainmentPercent = min;
        MaxAttainmentPercent = max;
        RatePercent = rate;
    }
}
