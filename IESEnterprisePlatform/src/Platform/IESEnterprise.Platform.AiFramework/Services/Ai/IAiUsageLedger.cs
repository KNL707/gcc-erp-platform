namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>Today's AI token use for one tenant, and the cap (if any).</summary>
/// <param name="TokensUsedToday">Tokens recorded since 00:00 UTC.</param>
/// <param name="DailyCap">Null or 0 means "no cap".</param>
public sealed record AiUsageStatus(long TokensUsedToday, long? DailyCap)
{
    public bool IsOverCap => DailyCap is > 0 && TokensUsedToday >= DailyCap;
}

/// <summary>
/// P4-03: reports a tenant's AI token use against its daily cap (UTC day). Read-only - usage itself is
/// written by the P3-04 telemetry sink, so there is one source of truth. Optional for
/// <see cref="AiProviderFallbackChain"/>: hosts that do not register it behave exactly as before.
/// Only calls that go through the chain are counted; streaming chat (AiAssistOrchestrator) does not
/// use the chain and is NOT covered.
/// </summary>
public interface IAiUsageLedger
{
    Task<AiUsageStatus> GetStatusAsync(Guid tenantId, CancellationToken ct = default);
}
