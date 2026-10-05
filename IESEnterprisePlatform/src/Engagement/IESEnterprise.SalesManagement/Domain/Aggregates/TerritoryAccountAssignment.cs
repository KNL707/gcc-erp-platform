using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// FC-5 — effective-dated account → territory assignment (no CRM FK; AccountId is a bare Guid).
/// History is append-only: EndAssignment closes a row; never edit EffectiveFrom in place.
/// Invariant: at most one active assignment per account on any calendar date.
/// </summary>
public sealed class TerritoryAccountAssignment
{
    public TerritoryAccountAssignmentId Id { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    public Guid TerritoryId { get; private set; }
    /// <summary>Bare CRM Account id — no cross-context FK (rule 5.45).</summary>
    public Guid AccountId { get; private set; }
    public DateOnly EffectiveFrom { get; private set; }
    public DateOnly? EffectiveTo { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid? UpdatedByUserId { get; private set; }

    private TerritoryAccountAssignment() { }

    public static TerritoryAccountAssignment Assign(
        TenantId tenantId,
        Guid territoryId,
        Guid accountId,
        DateOnly effectiveFrom,
        Guid? updatedByUserId = null)
    {
        if (territoryId == Guid.Empty)
            throw new SalesDomainException("TerritoryId is required.");
        if (accountId == Guid.Empty)
            throw new SalesDomainException("AccountId is required.");

        return new TerritoryAccountAssignment
        {
            Id = TerritoryAccountAssignmentId.New(),
            TenantId = tenantId,
            TerritoryId = territoryId,
            AccountId = accountId,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = null,
            UpdatedAt = DateTimeOffset.UtcNow,
            UpdatedByUserId = updatedByUserId,
        };
    }

    public void EndAssignment(DateOnly effectiveTo, Guid? updatedByUserId = null)
    {
        if (EffectiveTo is not null)
            throw new SalesDomainException("Assignment is already ended.");
        if (effectiveTo < EffectiveFrom)
            throw new SalesDomainException("EffectiveTo must be on or after EffectiveFrom.");

        EffectiveTo = effectiveTo;
        UpdatedAt = DateTimeOffset.UtcNow;
        UpdatedByUserId = updatedByUserId;
    }

    public bool IsActiveOn(DateOnly asOf) =>
        EffectiveFrom <= asOf && (EffectiveTo is null || EffectiveTo >= asOf);

    /// <summary>True if the half-open ranges would both cover any shared day.</summary>
    public static bool RangesOverlap(
        DateOnly fromA, DateOnly? toA,
        DateOnly fromB, DateOnly? toB)
    {
        var endA = toA ?? DateOnly.MaxValue;
        var endB = toB ?? DateOnly.MaxValue;
        return fromA <= endB && fromB <= endA;
    }
}
