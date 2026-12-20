using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Xunit;

namespace IESEnterprise.CustomerRelationship.Tests;

public sealed class OpportunityRevenueSplitTests
{
    private static readonly TenantId Tenant = new(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private static readonly OpportunityId Opp = new(Guid.Parse("22222222-2222-2222-2222-222222222222"));

    [Fact]
    public void Valid_splits_totaling_100_pass()
    {
        var splits = new[]
        {
            OpportunityRevenueSplit.Create(Tenant, Opp, Guid.NewGuid(), 60m, "A"),
            OpportunityRevenueSplit.Create(Tenant, Opp, Guid.NewGuid(), 40m, "B"),
        };
        OpportunityRevenueSplit.EnsureValidSet(splits);
    }

    [Fact]
    public void Splits_not_totaling_100_throw()
    {
        var splits = new[]
        {
            OpportunityRevenueSplit.Create(Tenant, Opp, Guid.NewGuid(), 50m),
            OpportunityRevenueSplit.Create(Tenant, Opp, Guid.NewGuid(), 40m),
        };
        Assert.Throws<CrmDomainException>(() => OpportunityRevenueSplit.EnsureValidSet(splits));
    }

    [Fact]
    public void Duplicate_user_throws()
    {
        var user = Guid.NewGuid();
        var splits = new[]
        {
            OpportunityRevenueSplit.Create(Tenant, Opp, user, 50m),
            OpportunityRevenueSplit.Create(Tenant, Opp, user, 50m),
        };
        Assert.Throws<CrmDomainException>(() => OpportunityRevenueSplit.EnsureValidSet(splits));
    }

    [Fact]
    public void Empty_set_throws()
    {
        Assert.Throws<CrmDomainException>(() =>
            OpportunityRevenueSplit.EnsureValidSet(Array.Empty<OpportunityRevenueSplit>()));
    }
}
