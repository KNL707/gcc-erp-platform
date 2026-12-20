using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using Xunit;

namespace IESEnterprise.SalesManagement.Tests;

public sealed class ContractCallOffEntryTests
{
    private static TenantId Tid => new(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));

    [Fact]
    public void Consume_requires_positive_amount()
    {
        Assert.Throws<SalesDomainException>(() =>
            ContractCallOffEntry.Consume(Tid, Guid.NewGuid(), Guid.NewGuid(), 0m));
    }

    [Fact]
    public void Release_builds_release_type()
    {
        var e = ContractCallOffEntry.Release(Tid, Guid.NewGuid(), Guid.NewGuid(), 100m);
        Assert.Equal(ContractCallOffEntryType.Release, e.EntryType);
        Assert.Equal(100m, e.Amount);
    }
}

public sealed class SalesContractCallOffDomainTests
{
    [Fact]
    public void Active_contract_total_is_commitment_ceiling()
    {
        var tid = new TenantId(Guid.NewGuid());
        var c = SalesContract.CreateStandalone(tid, Guid.NewGuid(), "CTR-X", Guid.NewGuid(), "AED");
        c.AddLine("Bucket", 1, 5000m);
        c.Activate();
        Assert.Equal(5000m, c.TotalValue);
        Assert.Equal(SalesContractStatus.Active, c.Status);
    }
}
