namespace IESEnterprise.CampaignManagement.Infrastructure.Configuration;

/// <summary>
/// CAM-BUDGET-6 / D7 — hard budget limit is feature-flagged.
/// Section: "CampaignBudget"
/// </summary>
public sealed class CampaignBudgetOptions
{
    public const string SectionName = "CampaignBudget";

    /// <summary>
    /// When true, blocks send/activate and blocks new Committed/Actual spend
    /// that would push Actual + Committed past planned budget.
    /// Default false (warnings only).
    /// </summary>
    public bool HardLimitEnabled { get; set; }

    /// <summary>Soft warning threshold as percent of planned (default 80).</summary>
    public decimal SoftLimitPercent { get; set; } = 80m;
}
