using IESEnterprise.Platform.AiFramework.Services.Ai;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Web.Services.Ai;

/// <summary>
/// P1-03b: Web has no tenant-registry access, so the kill switch is read from the Api (GET /api/ai/status), which derives
/// the tenant from the caller's token (the tenantId argument is therefore informational only).
/// Scoped per circuit with a 30 s cache. Any failure returns null, which callers treat as "AI disabled" (fail closed).
/// </summary>
public sealed class ApiBackedTenantAiSettingsProvider(ApiClient api, ILogger<ApiBackedTenantAiSettingsProvider> logger)
    : ITenantAiSettingsProvider
{
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(30);
    private TenantAiSettings? _cached;
    private DateTimeOffset _cachedAt;

    public async Task<TenantAiSettings?> GetAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (_cached is not null && DateTimeOffset.UtcNow - _cachedAt < Ttl)
            return _cached;

        try
        {
            var status = await api.GetAiStatusAsync(ct);
            if (status is null) return null;
            _cached = new TenantAiSettings(status.AiEnabled, null);
            _cachedAt = DateTimeOffset.UtcNow;
            return _cached;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read AI status from the Api; treating AI as disabled.");
            return null;
        }
    }
}