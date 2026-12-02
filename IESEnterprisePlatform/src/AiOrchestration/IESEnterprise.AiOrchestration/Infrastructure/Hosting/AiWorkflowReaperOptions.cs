namespace IESEnterprise.AiOrchestration.Infrastructure.Hosting;

/// <summary>
/// P2-02 configuration for the stuck-Executing reaper.
/// Bound from configuration section "AiOrchestration:Reaper".
/// </summary>
public sealed class AiWorkflowReaperOptions
{
    public const string SectionName = "AiOrchestration:Reaper";

    /// <summary>
    /// When false, the hosted service is registered but no-ops every cycle.
    /// Default true so production gets protection; disable in tests if needed.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// How often the reaper scans all active tenants. Default 5 minutes.
    /// </summary>
    public int IntervalMinutes { get; set; } = 5;

    /// <summary>
    /// Runs still in Executing whose ApprovedAt is older than this many minutes
    /// are moved to Failed. Default 45 minutes.
    /// </summary>
    public int StuckThresholdMinutes { get; set; } = 45;
}
