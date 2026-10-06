namespace IESEnterprise.SalesManagement.Application.Forecasting;

/// <summary>
/// FC-9 — pure deterministic at-risk flags (no I/O). Unit-test without mocks.
/// Thresholds are draft until Sales Ops signs off.
/// </summary>
public interface IAtRiskEvaluator
{
    IReadOnlyList<string> Evaluate(AtRiskLineInput line, AtRiskThresholds thresholds, DateTimeOffset asOfUtc);
}

public sealed record AtRiskLineInput(
    DateTimeOffset? ExpectedCloseDate,
    string? Stage,
    string? Category,
    decimal? ProbabilityPercent,
    decimal? EstimatedValue,
    DateTimeOffset? LastStageChangedAt,
    DateTimeOffset? LastActivityAt);

public sealed record AtRiskThresholds(
    int NoStageMovementDays = 14,
    decimal CommitProbabilityFloor = 50m,
    int CloseSoonDays = 14,
    int NoActivityDays = 14);

public sealed class AtRiskEvaluator : IAtRiskEvaluator
{
    public IReadOnlyList<string> Evaluate(
        AtRiskLineInput line,
        AtRiskThresholds thresholds,
        DateTimeOffset asOfUtc)
    {
        var reasons = new List<string>();

        if (line.ExpectedCloseDate is DateTimeOffset close && close < asOfUtc)
            reasons.Add("Expected close date has already passed.");

        if (line.LastStageChangedAt is DateTimeOffset stageAt)
        {
            var days = (asOfUtc - stageAt).TotalDays;
            if (days >= thresholds.NoStageMovementDays)
                reasons.Add($"No stage movement for {thresholds.NoStageMovementDays}+ days.");
        }

        if (string.Equals(line.Category, "Commit", StringComparison.OrdinalIgnoreCase)
            && line.ProbabilityPercent is decimal p
            && p < thresholds.CommitProbabilityFloor)
        {
            reasons.Add($"Commit category with probability {p:N0}% below floor {thresholds.CommitProbabilityFloor:N0}%.");
        }

        if (line.ExpectedCloseDate is DateTimeOffset soon
            && soon >= asOfUtc
            && (soon - asOfUtc).TotalDays <= thresholds.CloseSoonDays)
        {
            var stage = line.Stage ?? string.Empty;
            if (stage.Contains("Prospecting", StringComparison.OrdinalIgnoreCase)
                || stage.Contains("Qualification", StringComparison.OrdinalIgnoreCase))
            {
                reasons.Add("Close date within 14 days but stage still early (Prospecting/Qualification).");
            }
        }

        if (line.EstimatedValue is null || line.EstimatedValue <= 0)
            reasons.Add("No estimated value set.");

        if (line.LastActivityAt is DateTimeOffset act)
        {
            if ((asOfUtc - act).TotalDays >= thresholds.NoActivityDays)
                reasons.Add($"No activity for {thresholds.NoActivityDays}+ days.");
        }

        return reasons;
    }
}
