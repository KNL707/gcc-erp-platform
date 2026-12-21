namespace IESEnterprise.CustomerRelationship.Application.Services.Ai;

/// <summary>
/// SLS-27 — maps deterministic health factors to a next-best-action.
/// Pure function: same factors → same recommendation (rule 5.47).
/// No PII, no cost/margin fields (AgentReportPolicy / rule 5.53 safe).
/// </summary>
public static class NextBestActionAdvisor
{
    public sealed record Result(
        Guid OpportunityId,
        int? HealthScore,
        string Band,
        string PrimaryActionCode,
        string PrimaryAction,
        IReadOnlyList<string> SupportingActions);

    public static Result FromHealth(
        Guid opportunityId,
        int? score,
        string band,
        IReadOnlyList<OpportunityHealthFactor> factors)
    {
        if (string.Equals(band, nameof(OpportunityHealthBand.NotScored), StringComparison.OrdinalIgnoreCase)
            || score is null)
        {
            return new Result(
                opportunityId,
                null,
                band,
                "none",
                "Opportunity is closed or not scored — no open-pipeline action.",
                []);
        }

        var ordered = factors.OrderByDescending(f => f.Points).ThenBy(f => f.Code, StringComparer.Ordinal).ToList();
        if (ordered.Count == 0)
        {
            return new Result(
                opportunityId,
                score,
                band,
                "maintain_momentum",
                "Health is strong — keep the next scheduled touch and protect the close date.",
                ["Confirm next meeting is on the calendar.", "Verify estimated value is still accurate."]);
        }

        var primary = MapFactor(ordered[0]);
        var supporting = ordered.Skip(1).Take(3).Select(f => MapFactor(f).Action).ToList();

        return new Result(
            opportunityId,
            score,
            band,
            primary.Code,
            primary.Action,
            supporting);
    }

    private static (string Code, string Action) MapFactor(OpportunityHealthFactor factor) =>
        factor.Code switch
        {
            "no_activity" or "activity_stale" =>
                ("log_activity", "Log a call or meeting with the buyer — activity is missing or stale."),
            "overdue_tasks" =>
                ("clear_overdue_tasks", "Complete or reschedule overdue open tasks on this opportunity."),
            "stage_age" =>
                ("advance_or_reassess_stage", "Deal is aging in stage — advance stage with evidence or reassess qualification."),
            "close_date_overdue" =>
                ("reset_close_date", "Expected close date has passed — reset a realistic date or move to Closed Lost."),
            "close_date_unrealistic" =>
                ("align_close_date_or_stage", "Close date is near but stage is early — either accelerate stage work or push the date."),
            "no_close_date" =>
                ("set_close_date", "Set an expected close date so the pipeline forecast is credible."),
            "no_value" =>
                ("set_estimated_value", "Capture estimated deal value (and currency) before forecasting."),
            "no_owner" =>
                ("assign_owner", "Assign an owner so accountability and follow-up are clear."),
            _ =>
                ("review_factors", factor.Message)
        };
}
