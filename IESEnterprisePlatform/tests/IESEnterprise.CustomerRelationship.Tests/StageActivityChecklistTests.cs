using IESEnterprise.CustomerRelationship.Application;
using IESEnterprise.CustomerRelationship.Application.Services.Ai;
using IESEnterprise.CustomerRelationship.Domain.Exceptions;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using Xunit;

namespace IESEnterprise.CustomerRelationship.Tests;

public sealed class StageActivityChecklistTests
{
    [Fact]
    public void Qualification_has_required_budget_item()
    {
        var required = StageActivityChecklist.RequiredForAdvance("Qualification");
        Assert.Contains(required, i => i.Code == "budget_confirmed");
    }

    [Fact]
    public void ClosedWon_has_empty_checklist()
    {
        Assert.Empty(StageActivityChecklist.ForStage("ClosedWon"));
    }

    [Fact]
    public void Health_scorer_flags_stall_when_days_exceed_limit()
    {
        var result = OpportunityHealthScorer.Score(
            new OpportunityHealthInput(
                OpportunityStatus.Prospecting,
                DaysInCurrentStage: 40,
                ExpectedCloseDate: DateTimeOffset.UtcNow.AddDays(30),
                EstimatedValue: 1000m,
                HasOwner: true,
                DaysSinceLastActivity: 3,
                OverdueOpenTasks: 0),
            DateTimeOffset.UtcNow);

        Assert.True(result.Band != OpportunityHealthBand.Healthy);
        Assert.Contains(result.Factors, f => f.Code == "stage_age");
    }

    [Fact]
    public void Guard_noop_when_enforce_false()
    {
        StageChecklistAdvanceGuard.EnsureReadyToLeaveStage(
            "Qualification",
            new Dictionary<string, bool>(),
            enforce: false);
    }

    [Fact]
    public void Guard_throws_when_enforce_and_required_missing()
    {
        Assert.Throws<CrmDomainException>(() =>
            StageChecklistAdvanceGuard.EnsureReadyToLeaveStage(
                "Qualification",
                new Dictionary<string, bool>(),
                enforce: true));
    }
}
