using IESEnterprise.CustomerRelationship.Application.Services.Ai;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Tests;

/// <summary>P4-02: the deterministic health score. Weights are DRAFT - these tests pin current behaviour.</summary>
public sealed class OpportunityHealthScorerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    // A fully healthy opportunity; each test changes ONE thing.
    private static OpportunityHealthInput Healthy(OpportunityStatus status = OpportunityStatus.Proposal) => new(
        status, DaysInCurrentStage: 5, ExpectedCloseDate: Now.AddDays(30), EstimatedValue: 50_000m,
        HasOwner: true, DaysSinceLastActivity: 2, OverdueOpenTasks: 0);

    private static OpportunityHealthResult Run(OpportunityHealthInput i) => OpportunityHealthScorer.Score(i, Now);
    private static int Cost(OpportunityHealthResult r, string code) => r.Factors.Where(f => f.Code == code).Sum(f => f.Points);

    [Fact]
    public void Fully_healthy_opportunity_scores_100_with_no_factors()
    {
        var r = Run(Healthy());
        Assert.Equal(100, r.Score);
        Assert.Equal(OpportunityHealthBand.Healthy, r.Band);
        Assert.Empty(r.Factors);
    }

    [Theory]
    [InlineData(OpportunityStatus.ClosedWon)]
    [InlineData(OpportunityStatus.ClosedLost)]
    public void Closed_opportunities_are_not_scored(OpportunityStatus s)
    {
        var r = Run(Healthy(s) with { DaysSinceLastActivity = null, HasOwner = false });
        Assert.Null(r.Score);
        Assert.Equal(OpportunityHealthBand.NotScored, r.Band);
        Assert.Empty(r.Factors);
    }

    [Fact]
    public void Same_input_always_gives_the_same_result()
    {
        var input = Healthy() with { DaysSinceLastActivity = 20, OverdueOpenTasks = 2 };
        var a = Run(input); var b = Run(input);
        Assert.Equal(a.Score, b.Score);
        Assert.Equal(a.Factors, b.Factors);
    }

    // ── stage age ─────────────────────────────────────────────────────────
    [Theory]
    [InlineData(OpportunityStatus.Prospecting, 14, 0)]
    [InlineData(OpportunityStatus.Prospecting, 15, 10)]
    [InlineData(OpportunityStatus.Prospecting, 29, 25)]
    [InlineData(OpportunityStatus.Proposal, 21, 0)]
    [InlineData(OpportunityStatus.Proposal, 22, 10)]
    [InlineData(OpportunityStatus.Negotiation, 43, 25)]
    public void Stage_age_penalty_by_stage(OpportunityStatus s, int days, int expected) =>
        Assert.Equal(expected, Cost(Run(Healthy(s) with { DaysInCurrentStage = days }), "stage_age"));

    // ── close date ────────────────────────────────────────────────────────
    [Fact]
    public void Missing_close_date_costs_more_in_late_stages()
    {
        Assert.Equal(10, Cost(Run(Healthy(OpportunityStatus.Qualification) with { ExpectedCloseDate = null }), "no_close_date"));
        Assert.Equal(15, Cost(Run(Healthy(OpportunityStatus.Negotiation) with { ExpectedCloseDate = null }), "no_close_date"));
    }

    [Theory]
    [InlineData(-1, 15)]
    [InlineData(-14, 15)]
    [InlineData(-15, 25)]
    [InlineData(-60, 25)]
    public void Overdue_close_date_penalty(int daysFromNow, int expected) =>
        Assert.Equal(expected, Cost(Run(Healthy() with { ExpectedCloseDate = Now.AddDays(daysFromNow) }), "close_date_overdue"));

    [Fact]
    public void Close_date_today_is_not_overdue() =>
        Assert.Equal(0, Cost(Run(Healthy() with { ExpectedCloseDate = Now }), "close_date_overdue"));

    [Fact]
    public void Closing_within_a_week_while_still_early_stage_is_flagged_unrealistic()
    {
        Assert.Equal(10, Cost(Run(Healthy(OpportunityStatus.Prospecting) with { ExpectedCloseDate = Now.AddDays(5) }), "close_date_unrealistic"));
        Assert.Equal(0, Cost(Run(Healthy(OpportunityStatus.Negotiation) with { ExpectedCloseDate = Now.AddDays(5) }), "close_date_unrealistic"));
    }

    // ── activity ──────────────────────────────────────────────────────────
    [Theory]
    [InlineData(0, 0)]
    [InlineData(7, 0)]
    [InlineData(8, 5)]
    [InlineData(14, 5)]
    [InlineData(15, 15)]
    [InlineData(30, 15)]
    [InlineData(31, 25)]
    public void Activity_recency_penalty(int days, int expected) =>
        Assert.Equal(expected, Cost(Run(Healthy() with { DaysSinceLastActivity = days }), "activity_stale"));

    [Fact]
    public void Never_contacted_costs_25() =>
        Assert.Equal(25, Cost(Run(Healthy() with { DaysSinceLastActivity = null }), "no_activity"));

    // ── tasks, value, owner ───────────────────────────────────────────────
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 5)]
    [InlineData(3, 15)]
    [InlineData(10, 15)]   // capped
    public void Overdue_tasks_cost_5_each_capped_at_15(int count, int expected) =>
        Assert.Equal(expected, Cost(Run(Healthy() with { OverdueOpenTasks = count }), "overdue_tasks"));

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-5.0)]
    public void Missing_or_non_positive_value_is_penalised(double? v) =>
        Assert.Equal(10, Cost(Run(Healthy() with { EstimatedValue = v is null ? null : (decimal)v }), "no_value"));

    [Fact]
    public void Value_penalty_is_smaller_early() =>
        Assert.Equal(5, Cost(Run(Healthy(OpportunityStatus.Prospecting) with { EstimatedValue = null }), "no_value"));

    [Fact]
    public void Unowned_opportunity_costs_10() =>
        Assert.Equal(10, Cost(Run(Healthy() with { HasOwner = false }), "no_owner"));

    // ── bands, floor, ordering ────────────────────────────────────────────
    [Fact]
    public void Band_boundaries()
    {
        // no owner (10) + 4 overdue tasks (capped 15) = 25 lost -> 75 -> Healthy
        var healthy = Run(Healthy() with { HasOwner = false, OverdueOpenTasks = 4 });
        Assert.Equal(75, healthy.Score);
        Assert.Equal(OpportunityHealthBand.Healthy, healthy.Band);

        // ...plus no value in a late stage (10) = 35 lost -> 65 -> AtRisk
        var atRisk = Run(Healthy() with { HasOwner = false, OverdueOpenTasks = 4, EstimatedValue = null });
        Assert.Equal(65, atRisk.Score);
        Assert.Equal(OpportunityHealthBand.AtRisk, atRisk.Band);

        // ...plus never contacted (25) = 60 lost -> 40 -> still AtRisk (40 is the lower edge)
        var edge = Run(Healthy() with { HasOwner = false, OverdueOpenTasks = 4, EstimatedValue = null, DaysSinceLastActivity = null });
        Assert.Equal(40, edge.Score);
        Assert.Equal(OpportunityHealthBand.AtRisk, edge.Band);

        // ...plus no close date in a late stage (15) = 75 lost -> 25 -> Critical
        var critical = Run(Healthy() with { HasOwner = false, OverdueOpenTasks = 4, EstimatedValue = null, DaysSinceLastActivity = null, ExpectedCloseDate = null });
        Assert.Equal(25, critical.Score);
        Assert.Equal(OpportunityHealthBand.Critical, critical.Band);
    }

    [Fact]
    public void Worst_case_floors_at_zero_and_is_critical()
    {
        var r = Run(new OpportunityHealthInput(OpportunityStatus.Negotiation, 90, null, null, false, null, 9));
        Assert.Equal(0, r.Score);
        Assert.Equal(OpportunityHealthBand.Critical, r.Band);
    }

    [Fact]
    public void Factors_are_listed_biggest_cost_first()
    {
        var r = Run(Healthy() with { DaysSinceLastActivity = null, HasOwner = false, OverdueOpenTasks = 1 });
        Assert.Equal(r.Factors.Select(f => f.Points).OrderByDescending(p => p), r.Factors.Select(f => f.Points));
        Assert.Equal("no_activity", r.Factors[0].Code);
    }

    [Fact]
    public void Every_factor_has_a_human_readable_message() =>
        Assert.All(Run(new OpportunityHealthInput(OpportunityStatus.Negotiation, 90, null, null, false, null, 3)).Factors,
            f => Assert.False(string.IsNullOrWhiteSpace(f.Message)));
}
