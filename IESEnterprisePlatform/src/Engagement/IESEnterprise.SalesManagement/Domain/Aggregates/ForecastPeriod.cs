using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// FC-6 — forecast period (Open | Locked). Locked periods reject submit/override/reopen writes.
/// </summary>
public sealed class ForecastPeriod
{
    public ForecastPeriodId Id { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    public QuotaPeriodType PeriodType { get; private set; }
    public DateOnly Start { get; private set; }
    public DateOnly End { get; private set; }
    public ForecastPeriodStatus Status { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private ForecastPeriod() { }

    public static ForecastPeriod Create(
        TenantId tenantId,
        QuotaPeriodType periodType,
        DateOnly start,
        DateOnly end)
    {
        if (end < start)
            throw new SalesDomainException("Period End must be on or after Start.");

        return new ForecastPeriod
        {
            Id = ForecastPeriodId.New(),
            TenantId = tenantId,
            PeriodType = periodType,
            Start = start,
            End = end,
            Status = ForecastPeriodStatus.Open,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
    }

    public void Lock()
    {
        if (Status == ForecastPeriodStatus.Locked)
            return;
        Status = ForecastPeriodStatus.Locked;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void EnsureOpenForWrite()
    {
        if (Status == ForecastPeriodStatus.Locked)
            throw new SalesDomainException("This forecast period is locked. No submit, override, or reopen is allowed.");
    }
}
