namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>
/// P7-01: closed set of autonomous actions a tenant may opt into.
/// v1 is recompute/suggest into AiFieldValue only — never CRM/Sales write tools.
/// </summary>
public static class AiAutonomyActions
{
    public const string RecomputeLeadFitScore = "recompute.lead_fit_score";
    public const string RecomputeOpportunityHealth = "recompute.opportunity_health";
    public const string EnrichStaleAiFields = "enrich.stale_ai_fields";

    public static readonly IReadOnlySet<string> Known = new HashSet<string>(StringComparer.Ordinal)
    {
        RecomputeLeadFitScore,
        RecomputeOpportunityHealth,
        EnrichStaleAiFields,
    };

    /// <summary>Normalizes raw tokens to known keys only (unknown discarded).</summary>
    public static IReadOnlyList<string> Normalize(IEnumerable<string>? raw)
    {
        if (raw is null) return Array.Empty<string>();
        return raw
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .Select(a => a.Trim())
            .Where(Known.Contains)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(a => a, StringComparer.Ordinal)
            .ToList();
    }

    public static string? ToStorage(IEnumerable<string>? actions)
    {
        var list = Normalize(actions);
        return list.Count == 0 ? null : string.Join(',', list);
    }

    public static IReadOnlyList<string> FromStorage(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return Array.Empty<string>();
        return Normalize(stored.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }
}
