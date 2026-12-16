using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Xunit;

namespace IESEnterprise.Platform.SharedKernel.Tests;

/// <summary>SLS-03 / ADR-022 — per-currency scale and tax snapshot math.</summary>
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
    public void Ten_bhd_at_10_percent_vat_is_one_bhd()
    {
        var snap = TaxSnapshot.FromNet(10.000m, 10m, "BH", "BHD");
        Assert.Equal(1.000m, snap.TaxAmount);
    }

    [Fact]
    public void Hundred_aed_at_5_percent_vat_is_five_aed()
    {
        var snap = TaxSnapshot.FromNet(100.00m, 5m, "AE", "AED");
        Assert.Equal(5.00m, snap.TaxAmount);
    }

    [Fact]
    public void Unsupported_currency_throws()
    {
        Assert.Throws<ArgumentException>(() => new Money(1m, "XXX"));
    }
}
