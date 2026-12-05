namespace IESEnterprise.Reporting.Abstractions;

/// <summary>
/// P4-01: which reports an AI agent may read. DEFAULT-DENY - a report is invisible to agents until its
/// exact key is added here on purpose. A new report therefore can never leak to an agent by accident.
///
/// Excluded on purpose: ops.* (platform operations / audit), security.* (users, roles, permissions),
/// composite.* (joins named people and per-rep activity), enterprise.* (organisation directory).
/// Revisit composite.* only with an explicit decision on exposing individual-level data to a model.
/// </summary>
public static class AgentReportPolicy
{
    public static readonly IReadOnlySet<string> AllowedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "crm.lead-conversion",
        "crm.lead-pipeline",
        "crm.opportunity-pipeline",
        "crm.opportunity-won-lost",
        "crm.stalled-leads",
        "sales.price-book-entries",
        "sales.quote-register",
        "sales.quote-win-rate",
        "sales.territory-coverage",
        "campaign.performance",
        "campaign.response-to-lead",
        "campaign.send-attempt-log",
    };

    /// <summary>Prefixes that can never be agent-readable, even if someone adds a key to <see cref="AllowedKeys"/>.</summary>
    public static readonly IReadOnlyList<string> NeverPrefixes = ["ops.", "security."];

    public static bool IsAgentReadable(string reportKey)
    {
        if (string.IsNullOrWhiteSpace(reportKey)) return false;
        foreach (var p in NeverPrefixes)
            if (reportKey.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return false;
        return AllowedKeys.Contains(reportKey.Trim());
    }
}
