using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Entities;

/// <summary>CM-5 — effective-dated credit limit history (append-only). SoD on increases.</summary>
public sealed class CustomerCreditLimitHistory : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public CustomerId CustomerId { get; private set; } = null!;
    public decimal? PreviousLimit { get; private set; }
    public decimal? NewLimit { get; private set; }
    public decimal? OverLimitTolerancePercent { get; private set; }
    public Guid ChangedByUserId { get; private set; }
    public Guid? ApprovedByUserId { get; private set; }
    public string? ChangeReason { get; private set; }
    public DateTimeOffset EffectiveFrom { get; private set; }
    public DateTimeOffset? EffectiveTo { get; private set; }

    private CustomerCreditLimitHistory() : base(Guid.NewGuid()) { }

    public static CustomerCreditLimitHistory Record(
        TenantId tenantId,
        CustomerId customerId,
        decimal? previousLimit,
        decimal? newLimit,
        decimal? overLimitTolerancePercent,
        Guid changedByUserId,
        Guid? approvedByUserId,
        string? changeReason,
        DateTimeOffset? effectiveFrom = null)
    {
        if (changedByUserId == Guid.Empty)
            throw new ArgumentException("ChangedByUserId is required.", nameof(changedByUserId));

        if (newLimit is { } n && previousLimit is { } p && n > p)
        {
            if (approvedByUserId is null || approvedByUserId == Guid.Empty)
                throw new ArgumentException(
                    "Raising a credit limit requires ApprovedByUserId (segregation of duties).",
                    nameof(approvedByUserId));
            if (approvedByUserId == changedByUserId)
                throw new ArgumentException(
                    "Credit limit increase must be approved by a different user.",
                    nameof(approvedByUserId));
        }

        return new CustomerCreditLimitHistory
        {
            TenantId = tenantId,
            CustomerId = customerId,
            PreviousLimit = previousLimit,
            NewLimit = newLimit,
            OverLimitTolerancePercent = overLimitTolerancePercent,
            ChangedByUserId = changedByUserId,
            ApprovedByUserId = approvedByUserId,
            ChangeReason = string.IsNullOrWhiteSpace(changeReason) ? null : changeReason.Trim(),
            EffectiveFrom = effectiveFrom ?? DateTimeOffset.UtcNow
        };
    }

    public void Close(DateTimeOffset effectiveTo)
    {
        if (effectiveTo < EffectiveFrom)
            throw new ArgumentException("EffectiveTo cannot be before EffectiveFrom.");
        EffectiveTo = effectiveTo;
    }
}
