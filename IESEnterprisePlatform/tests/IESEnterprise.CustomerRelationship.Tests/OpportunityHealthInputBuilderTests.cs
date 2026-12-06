using IESEnterprise.CustomerRelationship.Application.Services.Ai;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Tests;

/// <summary>P4-04b: turning raw opportunity facts into the scorer's input.</summary>
public sealed class OpportunityHealthInputBuilderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Created = Now.AddDays(-60);

    private static OpportunityHealthInput Build(
        OpportunityStatus status = OpportunityStatus.Proposal,
        IEnumerable<OpportunityStageChange>? changes = null,
        IEnumerable<OpportunityActivitySignal>? activities = null,
        DateTimeOffset? close = null, decimal? value = 1000m, bool owner = true) =>
        OpportunityHealthInputBuilder.Build(status, Created, changes ?? [], close, value, owner, activities ?? [], Now);

    // ── days in stage ─────────────────────────────────────────────────────
    [Fact]
    public void Days_in_stage_counts_from_the_latest_change_into_the_current_stage() =>
        Assert.Equal(5, Build(changes:
        [
            new("Proposal", Now.AddDays(-30)),
            new("Negotiation", Now.AddDays(-20)),
            new("Proposal", Now.AddDays(-5)),      // moved back into Proposal 5 days ago
        ]).DaysInCurrentStage);

    [Fact]
    public void Days_in_stage_falls_back_to_creation_date_when_there_is_no_matching_change() =>
        Assert.Equal(60, Build(changes: [new("Qualification", Now.AddDays(-10))]).DaysInCurrentStage);

    [Fact]
    public void Stage_names_match_ignoring_case() =>
        Assert.Equal(3, Build(changes: [new("proposal", Now.AddDays(-3))]).DaysInCurrentStage);

    [Fact]
    public void Days_are_whole_and_never_negative()
    {
        Assert.Equal(0, Build(changes: [new("Proposal", Now.AddHours(-23))]).DaysInCurrentStage);
        Assert.Equal(0, Build(changes: [new("Proposal", Now.AddDays(2))]).DaysInCurrentStage);   // future-dated row
    }

    // ── recency of contact ────────────────────────────────────────────────
    [Fact]
    public void No_activities_means_never_contacted() =>
        Assert.Null(Build().DaysSinceLastActivity);

    [Fact]
    public void Last_activity_is_the_most_recent_one_that_actually_happened() =>
        Assert.Equal(2, Build(activities:
        [
            new("Completed", Now.AddDays(-9), null),
            new("Completed", Now.AddDays(-2), null),
            new("Completed", Now.AddDays(-20), null),
        ]).DaysSinceLastActivity);

    [Fact]
    public void Open_and_cancelled_activities_are_not_contact()
    {
        var input = Build(activities:
        [
            new("Open", Now.AddDays(-1), Now.AddDays(3)),        // a planned task is not contact
            new("Cancelled", Now.AddDays(-1), null),             // never happened
            new("Completed", Now.AddDays(-12), null),
        ]);
        Assert.Equal(12, input.DaysSinceLastActivity);
    }

    [Fact]
    public void Only_open_or_cancelled_activities_still_counts_as_never_contacted() =>
        Assert.Null(Build(activities: [new("Open", Now.AddDays(-1), Now.AddDays(3)), new("cancelled", Now.AddDays(-1), null)]).DaysSinceLastActivity);

    // ── overdue follow-ups ────────────────────────────────────────────────
    [Fact]
    public void Overdue_counts_only_open_activities_past_their_due_date() =>
        Assert.Equal(2, Build(activities:
        [
            new("Open", Now.AddDays(-5), Now.AddDays(-1)),       // overdue
            new("Open", Now.AddDays(-5), Now.AddMinutes(-1)),    // overdue
            new("Open", Now.AddDays(-5), Now.AddDays(1)),        // not yet due
            new("Open", Now.AddDays(-5), null),                  // no due date
            new("Completed", Now.AddDays(-5), Now.AddDays(-3)),  // done, so not overdue
            new("Cancelled", Now.AddDays(-5), Now.AddDays(-3)),
        ]).OverdueOpenTasks);

    // ── pass-through facts ────────────────────────────────────────────────
    [Fact]
    public void Facts_are_passed_through()
    {
        var close = Now.AddDays(14);
        var i = Build(OpportunityStatus.Negotiation, close: close, value: 250_000m, owner: false);
        Assert.Equal(OpportunityStatus.Negotiation, i.Status);
        Assert.Equal(close, i.ExpectedCloseDate);
        Assert.Equal(250_000m, i.EstimatedValue);
        Assert.False(i.HasOwner);
    }

    [Fact]
    public void Built_input_feeds_the_scorer_end_to_end()
    {
        // 40 days in Proposal (limit 21 -> over, not 2x -> 10), no close date (late stage -> 15),
        // last contact 20 days ago (-> 15), 1 overdue task (-> 5), no value (late -> 10), no owner (-> 10) = 65 lost -> 35.
        var input = Build(
            changes: [new("Proposal", Now.AddDays(-40))],
            activities: [new("Completed", Now.AddDays(-20), null), new("Open", Now.AddDays(-9), Now.AddDays(-2))],
            close: null, value: null, owner: false);

        var result = OpportunityHealthScorer.Score(input, Now);

        Assert.Equal(35, result.Score);
        Assert.Equal(OpportunityHealthBand.Critical, result.Band);
    }
}
