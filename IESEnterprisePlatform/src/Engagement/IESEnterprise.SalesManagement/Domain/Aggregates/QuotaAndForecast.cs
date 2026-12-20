using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>SLS-21b — quota plan header for a fiscal period.</summary>
public sealed class SalesQuotaPlan : AggregateRoot<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string Name { get; private set; } = null!;
    public DateOnly PeriodStart { get; private set; }
    public DateOnly PeriodEnd { get; private set; }
    public string CurrencyCode { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private SalesQuotaPlan() : base(Guid.NewGuid()) { }

    public static SalesQuotaPlan Create(
        TenantId tenantId,
        Guid businessUnitId,
        string name,
        DateOnly periodStart,
        DateOnly periodEnd,
        string currencyCode)
    {
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));
        if (periodEnd < periodStart)
            throw new SalesDomainException("PeriodEnd must be on or after PeriodStart.");
        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
            throw new SalesDomainException("CurrencyCode must be a 3-letter ISO code.");

        return new SalesQuotaPlan
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            Name = name.Trim(),
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    public void Deactivate() => IsActive = false;
}

/// <summary>SLS-21b — allocation to user and/or territory under a plan.</summary>
public sealed class QuotaAllocation : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid QuotaPlanId { get; private set; }
    public Guid? UserId { get; private set; }
    public Guid? SalesTerritoryId { get; private set; }
    public decimal Amount { get; private set; }

    private QuotaAllocation() : base(Guid.NewGuid()) { }

    public static QuotaAllocation Create(
        TenantId tenantId,
        Guid quotaPlanId,
        decimal amount,
        Guid? userId = null,
        Guid? salesTerritoryId = null)
    {
        if (quotaPlanId == Guid.Empty)
            throw new ArgumentException("QuotaPlanId is required.", nameof(quotaPlanId));
        if (amount < 0)
            throw new SalesDomainException("Amount cannot be negative.");
        if (userId is null && salesTerritoryId is null)
            throw new SalesDomainException("Either UserId or SalesTerritoryId is required.");

        return new QuotaAllocation
        {
            TenantId = tenantId,
            QuotaPlanId = quotaPlanId,
            UserId = userId is { } u && u != Guid.Empty ? u : null,
            SalesTerritoryId = salesTerritoryId is { } t && t != Guid.Empty ? t : null,
            Amount = Math.Round(amount, 4)
        };
    }
}

/// <summary>SLS-21b — forecast snapshot header for a period / BU.</summary>
public sealed class SalesForecast : AggregateRoot<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public DateOnly PeriodStart { get; private set; }
    public DateOnly PeriodEnd { get; private set; }
    public string CurrencyCode { get; private set; } = null!;
    public decimal PipelineAmount { get; private set; }
    public decimal BestCaseAmount { get; private set; }
    public decimal CommittedAmount { get; private set; }
    public decimal ClosedWonAmount { get; private set; }
    public DateTimeOffset GeneratedAt { get; private set; }

    private SalesForecast() : base(Guid.NewGuid()) { }

    public static SalesForecast Create(
        TenantId tenantId,
        Guid businessUnitId,
        DateOnly periodStart,
        DateOnly periodEnd,
        string currencyCode,
        decimal pipeline,
        decimal bestCase,
        decimal committed,
        decimal closedWon)
    {
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));
        if (periodEnd < periodStart)
            throw new SalesDomainException("PeriodEnd must be on or after PeriodStart.");

        return new SalesForecast
        {
            TenantId = tenantId,
            BusinessUnitId = businessUnitId,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            PipelineAmount = Math.Round(pipeline, 4),
            BestCaseAmount = Math.Round(bestCase, 4),
            CommittedAmount = Math.Round(committed, 4),
            ClosedWonAmount = Math.Round(closedWon, 4),
            GeneratedAt = DateTimeOffset.UtcNow
        };
    }
}

/// <summary>SLS-21b — manual uplift/down on a forecast.</summary>
public sealed class ForecastAdjustment : Entity<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    public Guid ForecastId { get; private set; }
    public string Bucket { get; private set; } = null!; // Pipeline | BestCase | Committed | ClosedWon
    public decimal DeltaAmount { get; private set; }
    public string? Reason { get; private set; }
    public Guid? AdjustedByUserId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private ForecastAdjustment() : base(Guid.NewGuid()) { }

    public static ForecastAdjustment Create(
        TenantId tenantId,
        Guid forecastId,
        string bucket,
        decimal deltaAmount,
        string? reason = null,
        Guid? adjustedByUserId = null)
    {
        if (forecastId == Guid.Empty)
            throw new ArgumentException("ForecastId is required.", nameof(forecastId));
        var b = (bucket ?? "").Trim();
        if (b is not ("Pipeline" or "BestCase" or "Committed" or "ClosedWon"))
            throw new SalesDomainException("Bucket must be Pipeline, BestCase, Committed, or ClosedWon.");

        return new ForecastAdjustment
        {
            TenantId = tenantId,
            ForecastId = forecastId,
            Bucket = b,
            DeltaAmount = Math.Round(deltaAmount, 4),
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            AdjustedByUserId = adjustedByUserId is { } u && u != Guid.Empty ? u : null,
            CreatedAt = DateTimeOffset.UtcNow
        };
    }
}
