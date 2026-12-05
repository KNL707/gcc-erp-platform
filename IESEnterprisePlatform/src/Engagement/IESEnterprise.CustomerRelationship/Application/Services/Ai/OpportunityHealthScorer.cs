using IESEnterprise.CustomerRelationship.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Application.Services.Ai;

/// <summary>Plain facts about an opportunity. The caller gathers these; the scorer never touches a database.</summary>
public sealed record OpportunityHealthInput(
    OpportunityStatus Status,
    int DaysInCurrentStage,
    DateTimeOffset? ExpectedCloseDate,
    decimal? EstimatedValue,
    bool HasOwner,
    int? DaysSinceLastActivity,   // null = no activity ever logged
    int OverdueOpenTasks);

public enum OpportunityHealthBand { NotScored, Healthy, AtRisk, Critical }

/// <summary>One reason the score dropped. <see cref="Points"/> is how many points it cost.</summary>
public sealed record OpportunityHealthFactor(string Code, int Points, string Message);

public sealed record OpportunityHealthResult(
    int? Score, OpportunityHealthBand Band, IReadOnlyList<OpportunityHealthFactor> Factors);

/// <summary>
/// P4-02: DETERMINISTIC opportunity health (rule 5.47). Pure arithmetic - same input and same "asOf" always
/// give the same score, no network, no LLM. The LLM (P4-04) may only EXPLAIN this result, never change it.
///
/// DRAFT WEIGHTS: the numbers below are a strawman for review by whoever owns sales operations. They are
/// all in this one file so they can be tuned without touching anything else.
/// </summary>
public static class OpportunityHealthScorer
{
    // Expected maximum days an opportunity should sit in each stage (draft).
    private static readonly IReadOnlyDictionary<OpportunityStatus, int> StageDays = new Dictionary<OpportunityStatus, int>
    {
        [OpportunityStatus.Prospecting] = 14,
        [OpportunityStatus.Qualification] = 14,
        [OpportunityStatus.Proposal] = 21,
        [OpportunityStatus.Negotiation] = 21,
    };

    public static OpportunityHealthResult Score(OpportunityHealthInput i, DateTimeOffset asOf)
    {
        if (i.Status is OpportunityStatus.ClosedWon or OpportunityStatus.ClosedLost)
            return new OpportunityHealthResult(null, OpportunityHealthBand.NotScored, []);

        var factors = new List<OpportunityHealthFactor>();
        var lateStage = i.Status is OpportunityStatus.Proposal or OpportunityStatus.Negotiation;

        // 1. Time stuck in this stage
        if (StageDays.TryGetValue(i.Status, out var limit) && i.DaysInCurrentStage > limit)
        {
            var pts = i.DaysInCurrentStage > limit * 2 ? 25 : 10;
            factors.Add(new("stage_age", pts,
                $"In {i.Status} for {i.DaysInCurrentStage} days (expected {limit} or fewer)."));
        }

        // 2. Close date
        if (i.ExpectedCloseDate is null)
        {
            factors.Add(new("no_close_date", lateStage ? 15 : 10, "No expected close date set."));
        }
        else
        {
            var daysToClose = (int)Math.Floor((i.ExpectedCloseDate.Value - asOf).TotalDays);
            if (daysToClose < -14)
                factors.Add(new("close_date_overdue", 25, $"Expected close date passed {-daysToClose} days ago."));
            else if (daysToClose < 0)
                factors.Add(new("close_date_overdue", 15, $"Expected close date passed {-daysToClose} days ago."));
            else if (daysToClose <= 7 && i.Status is OpportunityStatus.Prospecting or OpportunityStatus.Qualification)
                factors.Add(new("close_date_unrealistic", 10, $"Closes in {daysToClose} days but still in {i.Status}."));
        }

        // 3. Recency of contact
        if (i.DaysSinceLastActivity is null)
            factors.Add(new("no_activity", 25, "No activity has ever been logged."));
        else if (i.DaysSinceLastActivity > 30)
            factors.Add(new("activity_stale", 25, $"No activity for {i.DaysSinceLastActivity} days."));
        else if (i.DaysSinceLastActivity > 14)
            factors.Add(new("activity_stale", 15, $"No activity for {i.DaysSinceLastActivity} days."));
        else if (i.DaysSinceLastActivity > 7)
            factors.Add(new("activity_stale", 5, $"No activity for {i.DaysSinceLastActivity} days."));

        // 4. Overdue follow-ups (5 points each, capped at 15)
        if (i.OverdueOpenTasks > 0)
            factors.Add(new("overdue_tasks", Math.Min(15, i.OverdueOpenTasks * 5),
                $"{i.OverdueOpenTasks} overdue open task(s)."));

        // 5. Deal value
        if (i.EstimatedValue is null or <= 0)
            factors.Add(new("no_value", lateStage ? 10 : 5, "No estimated value set."));

        // 6. Ownership
        if (!i.HasOwner)
            factors.Add(new("no_owner", 10, "No owner assigned."));

        var score = Math.Max(0, 100 - factors.Sum(f => f.Points));
        var band = score >= 70 ? OpportunityHealthBand.Healthy
                 : score >= 40 ? OpportunityHealthBand.AtRisk
                 : OpportunityHealthBand.Critical;

        return new OpportunityHealthResult(score, band,
            factors.OrderByDescending(f => f.Points).ThenBy(f => f.Code, StringComparer.Ordinal).ToList());
    }
}
