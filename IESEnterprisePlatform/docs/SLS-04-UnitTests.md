# SLS-04 unit test snippets (paste into a test project)

```csharp
using IESEnterprise.SalesManagement.Domain.Services;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.Extensions.Options;
using Xunit;

public sealed class Sls04MarginAndRoleTests
{
    [Fact]
    public void Ten_percent_discount_requires_sales_manager()
    {
        var r = new ApproverRoleResolver();
        Assert.Equal(ApproverRoleResolver.RoleSalesManager, r.ResolveRequiredRoleForDiscount(10m));
        Assert.True(r.RoleSatisfies("SalesManager", ApproverRoleResolver.RoleSalesManager));
        Assert.False(r.RoleSatisfies("SalesRep", ApproverRoleResolver.RoleSalesManager));
    }

    [Fact]
    public void Margin_below_floor_is_blocked()
    {
        var eval = new MarginFloorEvaluator(Options.Create(new MarginFloorOptions
        {
            Enabled = true,
            MinimumMarginPercent = 10m
        }));

        // sell 100, cost 95 → 5% margin
        var result = eval.Evaluate(100m, 95m);
        Assert.False(result.IsAllowed);
        Assert.Equal(5m, result.EffectiveMarginPercent);
    }

    [Fact]
    public void Rejection_formats_with_notes()
    {
        var s = QuoteRejectionReasonFormatting.ToAuditString(
            QuoteRejectionReason.PriceTooHigh, "bid 12% over budget");
        Assert.Equal("PriceTooHigh: bid 12% over budget", s);
    }
}
```
