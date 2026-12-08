using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using Microsoft.Extensions.Caching.Memory;

namespace IESEnterprise.Api.Ai;

/// <summary>
/// Reads a tenant's AI settings from the tenant registry, with a short cache so the kill switch takes
/// effect quickly (30 s) without a registry round trip per AI call. The settings endpoint evicts the
/// entry on change, so an admin toggle applies immediately on this node.
/// </summary>
public sealed class RepositoryTenantAiSettingsProvider(
    ITenantRepository tenantRepository,
    IMemoryCache cache) : ITenantAiSettingsProvider
{
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(30);

    public static string CacheKey(Guid tenantId) => $"tenant-ai-settings:{tenantId}";

    public async Task<TenantAiSettings?> GetAsync(Guid tenantId, CancellationToken ct = default)
    {
        var key = CacheKey(tenantId);
        if (cache.TryGetValue(key, out TenantAiSettings? cached) && cached is not null)
            return cached;

        var tenant = await tenantRepository.FindByIdAsync(new TenantId(tenantId), ct);
        if (tenant is null)
            return null; // not cached — an unknown tenant must fail closed every time

        var settings = new TenantAiSettings(
            tenant.AiEnabled,
            tenant.PreferredAiProvider,
            tenant.AutonomyEnabled,
            AiAutonomyActions.FromStorage(tenant.AutonomyAllowedActions));
        cache.Set(key, settings, Ttl);
        return settings;
    }
}
