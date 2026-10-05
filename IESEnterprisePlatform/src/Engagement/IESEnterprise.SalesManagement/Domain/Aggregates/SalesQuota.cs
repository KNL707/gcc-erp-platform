using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// FC-5 — quota for a User or Territory for a Month/Quarter period.
/// Unique (TenantId, SubjectType, SubjectId, PeriodType, PeriodStart).
/// Rule 5.53: attainment is per subject against its own quota — never sum user + territory quotas.
/// </summary>
public sealed class SalesQuota
{
    public SalesQuotaId Id { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    public QuotaSubjectType SubjectType { get; private set; }
    public Guid SubjectId { get; private set; }
    public QuotaPeriodType PeriodType { get; private set; }
    public DateOnly PeriodStart { get; private set; }
    public string Currency { get; private set; } = null!;
    public decimal Amount { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid? UpdatedByUserId { get; private set; }

    private SalesQuota() { }

    public static SalesQuota Create(
        TenantId tenantId,
        QuotaSubjectType subjectType,
        Guid subjectId,
        QuotaPeriodType periodType,
        DateOnly periodStart,
        string currency,
        decimal amount,
        Guid? updatedByUserId = null)
    {
        if (subjectId == Guid.Empty)
            throw new SalesDomainException("SubjectId is required.");
        if (amount < 0m)
            throw new SalesDomainException("Quota amount cannot be negative.");

        return new SalesQuota
        {
            Id = SalesQuotaId.New(),
            TenantId = tenantId,
            SubjectType = subjectType,
            SubjectId = subjectId,
            PeriodType = periodType,
            PeriodStart = NormalizePeriodStart(periodType, periodStart),
            Currency = ExchangeRate.NormalizeCurrency(currency),
            Amount = amount,
            UpdatedAt = DateTimeOffset.UtcNow,
            UpdatedByUserId = updatedByUserId,
        };
    }

    public void SetAmount(decimal amount, string? currency = null, Guid? updatedByUserId = null)
    {
        if (amount < 0m)
            throw new SalesDomainException("Quota amount cannot be negative.");
        Amount = amount;
        if (currency is not null)
            Currency = ExchangeRate.NormalizeCurrency(currency);
        UpdatedAt = DateTimeOffset.UtcNow;
        UpdatedByUserId = updatedByUserId;
    }

    public static DateOnly NormalizePeriodStart(QuotaPeriodType periodType, DateOnly periodStart)
    {
        return periodType switch
        {
            QuotaPeriodType.Month => new DateOnly(periodStart.Year, periodStart.Month, 1),
            QuotaPeriodType.Quarter => new DateOnly(
                periodStart.Year,
                ((periodStart.Month - 1) / 3) * 3 + 1,
                1),
            _ => throw new SalesDomainException($"Unknown period type '{periodType}'.")
        };
    }
}
