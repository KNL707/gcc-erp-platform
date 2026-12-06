using IESEnterprise.CustomerRelationship.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Application.Services.Ai;

/// <summary>A stage change, as read from the opportunity's stage history.</summary>
public sealed record OpportunityStageChange(string ToStage, DateTimeOffset ChangedAt);

/// <summary>
/// One activity, reduced to what the health score needs. CRM does not reference the ActivityLog context
/// (ADR-004), so the caller (the Api, which sees both) maps its activity rows into this plain record.
/// </summary>
/// <param name="Status">"Open", "Completed" or "Cancelled".</param>
/// <param name="At">When it happened (OccurredAt, else CompletedAt, else CreatedAt). Only used for non-open activities.</param>
public sealed record OpportunityActivitySignal(string Status, DateTimeOffset At, DateTimeOffset? DueAt);

/// <summary>P4-04b: turns raw facts into the scorer's input. Pure - no I/O, time is passed in.</summary>
public static class OpportunityHealthInputBuilder
{
    public static OpportunityHealthInput Build(
        OpportunityStatus status,
        DateTimeOffset createdAt,
        IEnumerable<OpportunityStageChange> stageChanges,
        DateTimeOffset? expectedCloseDate,
        decimal? estimatedValue,
        bool hasOwner,
        IEnumerable<OpportunityActivitySignal> activities,
        DateTimeOffset asOf)
    {
        // Days in the current stage: since the most recent change INTO this stage; if there is none
        // (opportunity created straight into it), since it was created.
        var statusName = status.ToString();
        var entered = stageChanges
            .Where(c => string.Equals(c.ToStage, statusName, StringComparison.OrdinalIgnoreCase))
            .Select(c => (DateTimeOffset?)c.ChangedAt)
            .DefaultIfEmpty(null)
            .Max() ?? createdAt;

        var acts = activities.ToList();

        // Recency of contact: only activities that actually happened. An Open task is a plan, not contact,
        // and a Cancelled one never happened.
        var happened = acts
            .Where(a => !IsStatus(a, "Open") && !IsStatus(a, "Cancelled"))
            .Select(a => (DateTimeOffset?)a.At)
            .DefaultIfEmpty(null)
            .Max();

        // Overdue follow-ups: still Open and past their due date.
        var overdue = acts.Count(a => IsStatus(a, "Open") && a.DueAt is { } due && due < asOf);

        return new OpportunityHealthInput(
            status,
            DaysInCurrentStage: WholeDaysBetween(entered, asOf),
            ExpectedCloseDate: expectedCloseDate,
            EstimatedValue: estimatedValue,
            HasOwner: hasOwner,
            DaysSinceLastActivity: happened is { } last ? WholeDaysBetween(last, asOf) : null,
            OverdueOpenTasks: overdue);
    }

    private static bool IsStatus(OpportunityActivitySignal a, string status) =>
        string.Equals(a.Status, status, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whole days from <paramref name="from"/> to <paramref name="to"/>, never negative (clock skew, future dates).</summary>
    private static int WholeDaysBetween(DateTimeOffset from, DateTimeOffset to) =>
        Math.Max(0, (int)Math.Floor((to - from).TotalDays));
}
