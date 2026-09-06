using IESEnterprise.CustomerRelationship.Domain.Aggregates;

namespace IESEnterprise.CustomerRelationship.Application.Services;

public sealed class LeadScoringService : ILeadScoringService
{
    // ── Approved weights (sum to 100) ──────────────────────────────────
    private const int RecencyMaxPoints = 30;
    private const int RecencyFullWithinDays = 2;   // full points if last touch <= this many days ago
    private const int RecencyZeroAtDays = 30;      // zero points at/beyond this many days

    private const int ActivityCountMaxPoints = 20;
    private const int PointsPerActivity = 4;       // capped at 5 activities (5*4=20)
    private const int ActivityCountCap = 5;

    // Budget: full-relative-to-tenant-average-deal-size computation deferred
    // (plan's own permitted v1 fallback — "may need deferring to a simpler
    // has-a-budget-at-all boolean for v1 if the query is expensive/data is
    // too sparse"). This IS that fallback. Revisit once historical deal-size
    // data is queryable cheaply.
    private const int BudgetPoints = 25;

    private const int PriorityHighPoints = 15;
    private const int PriorityMediumPoints = 8;
    private const int PriorityLowPoints = 0;

    private const int ContactLinkedPoints = 5;
    private const int AccountLinkedPoints = 5;

    public LeadScoreResult ComputeScore(Lead lead, IReadOnlyList<DateTimeOffset> completedActivityTimestamps)
    {
        var now = DateTimeOffset.UtcNow;
        var daysSinceCreation = (int)(now - lead.CreatedAt).TotalDays;

        int? daysSinceLastActivity = completedActivityTimestamps.Count > 0
            ? (int)(now - completedActivityTimestamps.Max()).TotalDays
            : null;

        var activityCount = completedActivityTimestamps.Count;
        var hasBudget = lead.EstimatedBudget.HasValue;
        var hasContact = lead.ContactId is not null;
        var hasAccount = lead.AccountId is not null;

        var score =
            RecencyScore(daysSinceLastActivity) +
            ActivityCountScore(activityCount) +
            (hasBudget ? BudgetPoints : 0) +
            PriorityScore(lead.Priority) +
            (hasContact ? ContactLinkedPoints : 0) +
            (hasAccount ? AccountLinkedPoints : 0);

        var factors = new LeadScoreFactors(
            daysSinceCreation, daysSinceLastActivity, activityCount,
            hasBudget, lead.EstimatedBudget, lead.Priority.ToString(),
            hasContact, hasAccount);

        // Clamp defensively — max is exactly 100 by construction, but guard
        // against a future weight-table edit silently exceeding it.
        return new LeadScoreResult(Math.Clamp(score, 0, 100), factors);
    }

    private static int RecencyScore(int? daysSinceLastActivity)
    {
        if (daysSinceLastActivity is null) return 0;
        var d = daysSinceLastActivity.Value;
        if (d <= RecencyFullWithinDays) return RecencyMaxPoints;
        if (d >= RecencyZeroAtDays) return 0;

        var ratio = 1.0 - (d - RecencyFullWithinDays) / (double)(RecencyZeroAtDays - RecencyFullWithinDays);
        return (int)Math.Round(RecencyMaxPoints * ratio);
    }

    private static int ActivityCountScore(int count) =>
        Math.Min(count, ActivityCountCap) * PointsPerActivity;

    private static int PriorityScore(LeadPriority priority) => priority switch
    {
        LeadPriority.High => PriorityHighPoints,
        LeadPriority.Medium => PriorityMediumPoints,
        LeadPriority.Low => PriorityLowPoints,
        _ => 0
    };
}