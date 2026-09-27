using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;

namespace IESEnterprise.CampaignManagement.Application.Services;

/// <summary>
/// Redis-backed (IDistributedCache) cache-aside for WhatsApp template list + analytics.
/// ADR-012: Redis, not IMemoryCache. TTL 15 minutes; webhook (TPL-3) will call Invalidate*.
/// </summary>
public sealed class WhatsAppTemplateCacheService(IDistributedCache cache)
{
    private static readonly TimeSpan DefaultTtl = TimeSpan.FromMinutes(15);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string ListKey(string tenantSlug, Guid businessUnitId, string? afterCursor, string? nameFilter) =>
        $"wa:tpl:list:{tenantSlug}:{businessUnitId:D}:{afterCursor ?? "_"}:{nameFilter ?? "_"}";

    public static string AnalyticsKey(
        string tenantSlug, Guid businessUnitId, long startUnix, long endUnix, string templateIdsFingerprint) =>
        $"wa:tpl:analytics:{tenantSlug}:{businessUnitId:D}:{startUnix}:{endUnix}:{templateIdsFingerprint}";

    public static string InsightsFlagKey(string tenantSlug) =>
        $"wa:tpl:insights-enabled:{tenantSlug}";

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default) where T : class
    {
        var bytes = await cache.GetAsync(key, ct);
        if (bytes is null || bytes.Length == 0)
            return null;

        return JsonSerializer.Deserialize<T>(bytes, JsonOptions);
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? ttl = null, CancellationToken ct = default)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, JsonOptions);
        await cache.SetAsync(
            key,
            bytes,
            new DistributedCacheEntryOptions
            {
                SlidingExpiration = ttl ?? DefaultTtl
            },
            ct);
    }

    public Task InvalidateAsync(string key, CancellationToken ct = default) =>
        cache.RemoveAsync(key, ct);

    /// <summary>
    /// Evict analytics entries for a tenant + template (TPL-3 webhook will call this).
    /// List cache uses coarse tenant prefix eviction via known keys only — callers
    /// should invalidate list keys they know, or rely on 15-min TTL.
    /// </summary>
    public Task InvalidateInsightsFlagAsync(string tenantSlug, CancellationToken ct = default) =>
        cache.RemoveAsync(InsightsFlagKey(tenantSlug), ct);
}
