namespace IESEnterprise.Platform.AiFramework.Services.Ai;

/// <summary>A tenant's AI configuration as seen by the AI framework.</summary>
/// <param name="AiEnabled">Tenant-level kill switch. False blocks every AI call.</param>
/// <param name="PreferredProvider">Soft provider preference, or null for registration order.</param>
public sealed record TenantAiSettings(bool AiEnabled, string? PreferredProvider);

/// <summary>
/// Authoritative source of a tenant's AI settings. Implemented by the host that can reach the tenant
/// registry (Api); the framework itself never reaches into Provisioning's domain.
///
/// P1-03: <see cref="AiProviderFallbackChain"/> consults this on every call instead of trusting each
/// caller to populate <see cref="AiFeatureContext.AiEnabled"/> (no caller did, so the kill switch never fired).
/// </summary>
public interface ITenantAiSettingsProvider
{
    /// <summary>Returns the settings, or null when the tenant cannot be found (callers fail closed).</summary>
    Task<TenantAiSettings?> GetAsync(Guid tenantId, CancellationToken ct = default);
}
