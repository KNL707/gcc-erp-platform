using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Xunit;

namespace IESEnterprise.SalesManagement.Tests.Domain;

/// <summary>
/// SLS-25 — domain lease rules. Repository atomic SQL is the process-safe path;
/// these tests prove competing domain claims fail without the lease guard.
/// </summary>
public sealed class CallListLeaseTests
{
    private static CallList NewListWithOneParticipant()
    {
        var list = CallList.Create(
            new TenantId(Guid.NewGuid()),
            Guid.NewGuid(),
            "Morning dials",
            Guid.NewGuid());

        list.AddParticipant(Guid.NewGuid(), CallListRelatedEntityType.Lead, "Acme Lead", 1);
        return list;
    }

    [Fact]
    public void ClaimNext_FirstAgentWins_SecondAgentFails()
    {
        var list = NewListWithOneParticipant();
        var agentA = Guid.NewGuid();
        var agentB = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var first = list.ClaimNext(agentA, TimeSpan.FromMinutes(5), now);
        Assert.NotNull(first);
        Assert.Equal(CallListParticipantStatus.Claimed, first!.Status);
        Assert.Equal(agentA, first.LeaseOwnerUserId);

        Assert.Throws<SalesDomainException>(() =>
            list.ClaimParticipant(first.Id, agentB, TimeSpan.FromMinutes(5), now));
    }

    [Fact]
    public void ClaimNext_AfterLeaseExpires_SecondAgentCanTake()
    {
        var list = NewListWithOneParticipant();
        var agentA = Guid.NewGuid();
        var agentB = Guid.NewGuid();
        var t0 = DateTimeOffset.UtcNow;

        var first = list.ClaimNext(agentA, TimeSpan.FromMinutes(5), t0);
        Assert.NotNull(first);

        var afterExpiry = t0.AddMinutes(6);
        var second = list.ClaimNext(agentB, TimeSpan.FromMinutes(5), afterExpiry);
        Assert.NotNull(second);
        Assert.Equal(first!.Id, second!.Id);
        Assert.Equal(agentB, second.LeaseOwnerUserId);
    }

    [Fact]
    public void ClaimNext_WhenNoneAvailable_ReturnsNull()
    {
        var list = CallList.Create(
            new TenantId(Guid.NewGuid()),
            Guid.NewGuid(),
            "Empty",
            Guid.NewGuid());

        Assert.Null(list.ClaimNext(Guid.NewGuid(), TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void Complete_ClearsLease_AndRemovesFromQueue()
    {
        var list = NewListWithOneParticipant();
        var agent = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var claimed = list.ClaimNext(agent, TimeSpan.FromMinutes(5), now)!;
        list.CompleteParticipant(claimed.Id, agent);

        Assert.Equal(CallListParticipantStatus.Completed, claimed.Status);
        Assert.Null(claimed.LeaseOwnerUserId);
        Assert.Null(list.ClaimNext(Guid.NewGuid(), TimeSpan.FromMinutes(5), now));
    }
}
