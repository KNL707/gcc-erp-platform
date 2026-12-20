using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using Xunit;

namespace IESEnterprise.SalesManagement.Tests;

public sealed class SalesContractTests
{
    private static TenantId Tid => new(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private static Guid Bu => Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static Guid Cust => Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Fact]
    public void Activate_from_draft_with_line_succeeds()
    {
        var c = SalesContract.CreateStandalone(Tid, Bu, "CTR-1", Cust, "AED");
        c.AddLine("Retainer", 1, 1000m);
        c.Activate();
        Assert.Equal(SalesContractStatus.Active, c.Status);
        Assert.NotNull(c.ActivatedAt);
        Assert.Equal(1000m, c.TotalValue);
    }

    [Fact]
    public void Activate_without_lines_throws()
    {
        var c = SalesContract.CreateStandalone(Tid, Bu, "CTR-2", Cust, "AED");
        Assert.Throws<SalesDomainException>(() => c.Activate());
    }

    [Fact]
    public void Cannot_modify_after_activate()
    {
        var c = SalesContract.CreateStandalone(Tid, Bu, "CTR-3", Cust, "AED");
        c.AddLine("Item", 2, 50m);
        c.Activate();
        Assert.Throws<SalesDomainException>(() => c.AddLine("More", 1, 10m));
    }

    [Fact]
    public void CreateFromQuote_sets_source_and_lines()
    {
        var quoteId = Guid.NewGuid();
        var c = SalesContract.CreateFromQuote(
            Tid, Bu, "CTR-Q", Cust, quoteId, "USD",
            [("License", 10m, 100m, null)]);
        Assert.Equal(quoteId, c.SourceQuoteId);
        Assert.Single(c.Lines);
        Assert.Equal(1000m, c.TotalValue);
    }
}
