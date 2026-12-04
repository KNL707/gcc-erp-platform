namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>Today's AI token use for one tenant, and the cap (if any).</summary>
/// <param name="TokensUsedToday">Tokens recorded since 00:00 UTC.</param>
/// <param name="DailyCap">Null or 0 means "no cap".</param>
public sealed record AiUsageStatus(long TokensUsedToday, long? DailyCap)
{
    public bool IsOverCap => DailyCap is > 0 && TokensUsedToday >= DailyCap;
}

/// <summary>
/// P4-03: records AI token use and reports it against a per-tenant daily cap (UTC day).
/// Optional for <see cref="AiProviderFallbackChain"/> - hosts that register it get the cap and usage
/// recording; hosts that do not behave exactly as before. Only calls that go through the chain are counted;
/// streaming chat (AiAssistOrchestrator) does not use the chain and is NOT covered.
/// </summary>
public interface IAiUsageLedger
{
    Task<AiUsageStatus> GetStatusAsync(Guid tenantId, CancellationToken ct = default);

    Task RecordAsync(
        Guid tenantId, Guid businessUnitId, Guid userId, string featureKey, string provider,
        int promptTokens, int completionTokens, CancellationToken ct = default);
}
