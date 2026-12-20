using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// SLS-21a decision: tenant fiscal settings (not full AccountingCalendar).
/// Fiscal year starts on FiscalYearStartMonth / day 1.
/// </summary>
public sealed class TenantFiscalSettings : AggregateRoot<Guid>
{
    public TenantId TenantId { get; private set; } = null!;
    /// <summary>1–12. Default 1 (calendar year).</summary>
    public int FiscalYearStartMonth { get; private set; }
    public string ReportingCurrency { get; private set; } = null!;
    public DateTimeOffset UpdatedAt { get; private set; }

    private TenantFiscalSettings() : base(Guid.NewGuid()) { }

    public static TenantFiscalSettings Create(
        TenantId tenantId,
        int fiscalYearStartMonth = 1,
        string reportingCurrency = "AED")
    {
        if (fiscalYearStartMonth is < 1 or > 12)
            throw new SalesDomainException("FiscalYearStartMonth must be 1–12.");
        if (string.IsNullOrWhiteSpace(reportingCurrency) || reportingCurrency.Trim().Length != 3)
            throw new SalesDomainException("ReportingCurrency must be a 3-letter ISO code.");

        return new TenantFiscalSettings
        {
            TenantId = tenantId,
            FiscalYearStartMonth = fiscalYearStartMonth,
            ReportingCurrency = reportingCurrency.Trim().ToUpperInvariant(),
            UpdatedAt = DateTimeOffset.UtcNow
        };
    }

    public void Update(int fiscalYearStartMonth, string reportingCurrency)
    {
        if (fiscalYearStartMonth is < 1 or > 12)
            throw new SalesDomainException("FiscalYearStartMonth must be 1–12.");
        if (string.IsNullOrWhiteSpace(reportingCurrency) || reportingCurrency.Trim().Length != 3)
            throw new SalesDomainException("ReportingCurrency must be a 3-letter ISO code.");
        FiscalYearStartMonth = fiscalYearStartMonth;
        ReportingCurrency = reportingCurrency.Trim().ToUpperInvariant();
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

/// <summary>Pure period math for fiscal quarters / months.</summary>
public static class FiscalPeriodCalculator
{
    public sealed record PeriodBounds(DateOnly Start, DateOnly End, string Label);

    public static PeriodBounds QuarterContaining(DateOnly date, int fiscalYearStartMonth)
    {
        var fyStartYear = date.Month >= fiscalYearStartMonth ? date.Year : date.Year - 1;
        var fyStart = new DateOnly(fyStartYear, fiscalYearStartMonth, 1);

        // Quarter index 0..3 within fiscal year
        var monthsFromStart = (date.Year - fyStart.Year) * 12 + (date.Month - fyStart.Month);
        var q = monthsFromStart / 3;
        var qStart = fyStart.AddMonths(q * 3);
        var qEnd = qStart.AddMonths(3).AddDays(-1);
        return new PeriodBounds(qStart, qEnd, $"FY{fyStartYear}-Q{q + 1}");
    }

    public static PeriodBounds CurrentQuarter(DateOnly today, int fiscalYearStartMonth) =>
        QuarterContaining(today, fiscalYearStartMonth);
}
