using IESEnterprise.CustomerRelationship.Application.Services.Ai;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using Xunit;

namespace IESEnterprise.CustomerRelationship.Tests;

public sealed class NextBestActionAdvisorTests
{
    [Fact]
    public void FromHealth_NoFactors_MaintainsMomentum()
    {
        var r = NextBestActionAdvisor.FromHealth(Guid.NewGuid(), 90, "Healthy", []);
        Assert.Equal("maintain_momentum", r.PrimaryActionCode);
    }

    [Fact]
    public void FromHealth_StaleActivity_IsPrimary()
    {
        var factors = new List<OpportunityHealthFactor>
        {
            new("activity_stale", 25, "No activity for 40 days."),
            new("no_value", 5, "No estimated value set."),
        };

        var r = NextBestActionAdvisor.FromHealth(Guid.NewGuid(), 50, "AtRisk", factors);
        Assert.Equal("log_activity", r.PrimaryActionCode);
        Assert.Contains(r.SupportingActions, a => a.Contains("estimated", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void FromHealth_NotScored_NoAction()
    {
        var r = NextBestActionAdvisor.FromHealth(Guid.NewGuid(), null, "NotScored", []);
        Assert.Equal("none", r.PrimaryActionCode);
    }

    [Fact]
    public void OpportunityHealthScorer_And_Nba_Are_Deterministic()
    {
        var asOf = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var input = new OpportunityHealthInput(
            OpportunityStatus.Qualification,
            DaysInCurrentStage: 20,
            ExpectedCloseDate: asOf.AddDays(10),
            EstimatedValue: 10_000m,
            HasOwner: true,
            DaysSinceLastActivity: 20,
            OverdueOpenTasks: 1);

        var a = OpportunityHealthScorer.Score(input, asOf);
        var b = OpportunityHealthScorer.Score(input, asOf);
        Assert.Equal(a.Score, b.Score);
        Assert.Equal(a.Band, b.Band);

        var nba1 = NextBestActionAdvisor.FromHealth(Guid.NewGuid(), a.Score, a.Band.ToString(), a.Factors);
        var nba2 = NextBestActionAdvisor.FromHealth(Guid.NewGuid(), b.Score, b.Band.ToString(), b.Factors);
        Assert.Equal(nba1.PrimaryActionCode, nba2.PrimaryActionCode);
    }
}
