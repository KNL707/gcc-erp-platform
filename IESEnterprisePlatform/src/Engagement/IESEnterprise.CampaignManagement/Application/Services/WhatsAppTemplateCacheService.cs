using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;

namespace IESEnterprise.CampaignManagement.Application.Services;

/// <summary>
/// Redis-backed (IDistributedCache) cache-aside for WhatsApp template list + analytics.
/// ADR-012: Redis, not IMemoryCache. TTL 15 minutes; TPL-3 webhook evicts via InvalidateTemplateAsync.
/// </summary>
public sealed class WhatsAppTemplateCacheService(IDistributedCache cache)
{
    private static readonly TimeSpan DefaultTtl = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan IndexTtl = TimeSpan.FromMinutes(30); // outlives the entries it points to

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

    private static string TemplateIndexKey(string tenantSlug, string templateId) =>
        $"wa:tpl:idx:{tenantSlug}:{templateId}";

    private static string ListIndexKey(string tenantSlug) =>
        $"wa:tpl:listidx:{tenantSlug}";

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
            new DistributedCacheEntryOptions { SlidingExpiration = ttl ?? DefaultTtl },
            ct);
    }

    public Task InvalidateAsync(string key, CancellationToken ct = default) =>
        cache.RemoveAsync(key, ct);

    public Task InvalidateInsightsFlagAsync(string tenantSlug, CancellationToken ct = default) =>
        cache.RemoveAsync(InsightsFlagKey(tenantSlug), ct);

    // ── Eviction indexes (TPL-3) ──────────────────────────────────────────
    // IDistributedCache has no pattern-delete, so we record which cache keys
    // to drop. Read-modify-write is not atomic: two concurrent writers can
    // lose an index entry. Worst case that entry survives until its 15-min
    // TTL, which is the same as having no eviction at all.

    public Task TrackListKeyAsync(string tenantSlug, string cacheKey, CancellationToken ct = default) =>
        AddToIndexAsync(ListIndexKey(tenantSlug), cacheKey, ct);

    public async Task TrackAnalyticsKeyAsync(
        string tenantSlug, IEnumerable<string> templateIds, string cacheKey, CancellationToken ct = default)
    {
        foreach (var id in templateIds.Distinct())
            await AddToIndexAsync(TemplateIndexKey(tenantSlug, id), cacheKey, ct);
    }

    /// <summary>
    /// Evicts every analytics entry that included this template, plus ALL cached
    /// list pages for the tenant (a status change can add/remove a template from any page).
    /// Covers every BU, because the index keys are tenant-level.
    /// </summary>
    public async Task InvalidateTemplateAsync(string tenantSlug, string templateId, CancellationToken ct = default)
    {
        await EvictIndexAsync(TemplateIndexKey(tenantSlug, templateId), ct);
        await EvictIndexAsync(ListIndexKey(tenantSlug), ct);
    }

    private async Task AddToIndexAsync(string indexKey, string member, CancellationToken ct)
    {
        var members = await GetAsync<List<string>>(indexKey, ct) ?? [];
        if (members.Contains(member))
            return;

        members.Add(member);
        await SetAsync(indexKey, members, IndexTtl, ct);
    }

    private async Task EvictIndexAsync(string indexKey, CancellationToken ct)
    {
        var members = await GetAsync<List<string>>(indexKey, ct);
        if (members is not null)
            foreach (var key in members)
                await cache.RemoveAsync(key, ct);

        await cache.RemoveAsync(indexKey, ct);
    }
}