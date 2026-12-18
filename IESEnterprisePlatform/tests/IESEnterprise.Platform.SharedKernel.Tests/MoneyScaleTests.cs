using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Xunit;

namespace IESEnterprise.Platform.SharedKernel.Tests;

/// <summary>SLS-03 / ADR-022 — per-currency scale (Rule 5.49).</summary>
public sealed class MoneyScaleTests
{
    [Fact]
    public void Bhd_scale_is_three_decimal_places()
    {
        Assert.Equal(3, Money.ScaleFor("BHD"));
        var m = new Money(10.0004m, "BHD");
        Assert.Equal(10.000m, m.Amount);
    }

    [Fact]
    public void Aed_scale_is_two_decimal_places()
    {
        Assert.Equal(2, Money.ScaleFor("AED"));
        var m = new Money(100.005m, "AED");
        Assert.Equal(100.01m, m.Amount); // AwayFromZero
    }

    [Fact]
    public void Ten_bhd_times_ten_percent_rounds_to_one_bhd()
    {
        var tax = Money.RoundForCurrency(10.000m * 0.10m, "BHD");
        Assert.Equal(1.000m, tax);
    }

    [Fact]
    public void Hundred_aed_times_five_percent_is_five_aed()
    {
        var tax = Money.RoundForCurrency(100.00m * 0.05m, "AED");
        Assert.Equal(5.00m, tax);
    }

    [Fact]
    public void Unsupported_currency_throws()
    {
        Assert.Throws<ArgumentException>(() => new Money(1m, "XXX"));
    }
}
