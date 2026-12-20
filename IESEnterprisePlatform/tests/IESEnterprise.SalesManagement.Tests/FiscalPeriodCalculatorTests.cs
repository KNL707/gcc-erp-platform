using IESEnterprise.SalesManagement.Domain.Aggregates;
using Xunit;

namespace IESEnterprise.SalesManagement.Tests;

public sealed class FiscalPeriodCalculatorTests
{
    [Fact]
    public void Calendar_year_q1_jan()
    {
        var p = FiscalPeriodCalculator.QuarterContaining(new DateOnly(2026, 2, 15), fiscalYearStartMonth: 1);
        Assert.Equal(new DateOnly(2026, 1, 1), p.Start);
        Assert.Equal(new DateOnly(2026, 3, 31), p.End);
        Assert.Equal("FY2026-Q1", p.Label);
    }

    [Fact]
    public void Fiscal_year_starting_april_q1()
    {
        var p = FiscalPeriodCalculator.QuarterContaining(new DateOnly(2026, 5, 1), fiscalYearStartMonth: 4);
        Assert.Equal(new DateOnly(2026, 4, 1), p.Start);
        Assert.Equal(new DateOnly(2026, 6, 30), p.End);
    }

    [Fact]
    public void February_with_april_fy_is_q4()
    {
        var p = FiscalPeriodCalculator.QuarterContaining(new DateOnly(2026, 2, 1), fiscalYearStartMonth: 4);
        Assert.Equal(new DateOnly(2026, 1, 1), p.Start);
        Assert.Equal(new DateOnly(2026, 3, 31), p.End);
        Assert.Equal("FY2025-Q4", p.Label);
    }
}
