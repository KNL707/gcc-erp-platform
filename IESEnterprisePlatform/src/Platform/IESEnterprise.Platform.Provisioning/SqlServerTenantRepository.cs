using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Ports;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SharedKernelTenantId = IESEnterprise.Platform.SharedKernel.Domain.ValueObjects.TenantId;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Repositories;

/// <summary>
/// SQL Server implementation of both ITenantRepository (domain port)
/// and ITenantStore (multitenancy port).
///
/// ITenantRepository: used by application command/query handlers
/// ITenantStore: used by TenantResolutionMiddleware and SiloTenantConnectionResolver
///
/// Read results for ITenantStore are cached in-memory to avoid
/// a database hit on every HTTP request.
/// </summary>
public sealed class SqlServerTenantRepository(
    PlatformDbContext dbContext,
    IMemoryCache cache) : ITenantRepository, ITenantStore
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(30);

    // ── ITenantRepository ─────────────────────────────────────────────────

    public async Task<Tenant?> FindByIdAsync(
        TenantId id, CancellationToken cancellationToken = default) =>
        await dbContext.Tenants
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<Tenant?> FindBySlugAsync(
        TenantSlug slug, CancellationToken cancellationToken = default) =>
        await dbContext.Tenants
            .FirstOrDefaultAsync(t => t.Slug == slug, cancellationToken);

    public async Task<bool> SlugExistsAsync(
        TenantSlug slug, CancellationToken cancellationToken = default) =>
        await dbContext.Tenants
            .AnyAsync(t => t.Slug == slug, cancellationToken);

    public async Task AddAsync(
        Tenant tenant, CancellationToken cancellationToken = default)
    {
        await dbContext.Tenants.AddAsync(tenant, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCache(tenant.Slug.Value);
    }

    public async Task UpdateAsync(
        Tenant tenant, CancellationToken cancellationToken = default)
    {
        dbContext.Tenants.Update(tenant);
        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidateCache(tenant.Slug.Value);
    }

    public async Task<IReadOnlyList<Tenant>> GetAllActiveAsync(
        CancellationToken cancellationToken = default) =>
        await dbContext.Tenants
            .Where(t => t.Status == TenantStatus.Active)
            .ToListAsync(cancellationToken);

    // ── ITenantStore ──────────────────────────────────────────────────────

    public async Task<TenantSummary?> FindBySlugAsync(
        string slug, CancellationToken cancellationToken = default)
    {
        var cacheKey = $"tenant:slug:{slug}";

        if (cache.TryGetValue(cacheKey, out TenantSummary? cached))
            return cached;

        var tenant = await dbContext.Tenants
            .FirstOrDefaultAsync(t =>
                t.Slug == new TenantSlug(slug) &&
                t.Status == TenantStatus.Active,
                cancellationToken);

        if (tenant is null)
            return null;

        var summary = MapToSummary(tenant);
        cache.Set(cacheKey, summary,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = CacheDuration
            });

        return summary;
    }

    public async Task<TenantSummary?> FindByIdAsync(
        SharedKernelTenantId tenantId, CancellationToken cancellationToken = default)
    {
        var cacheKey = $"tenant:id:{tenantId.Value}";

        if (cache.TryGetValue(cacheKey, out TenantSummary? cached))
            return cached;

        var tenant = await dbContext.Tenants
            .FirstOrDefaultAsync(t =>
                t.Id == new TenantId(tenantId.Value) &&
                t.Status == TenantStatus.Active,
                cancellationToken);

        if (tenant is null)
            return null;

        var summary = MapToSummary(tenant);
        cache.Set(cacheKey, summary,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = CacheDuration
            });

        return summary;
    }

    // ITenantRepository implementation — returns domain aggregates
    async Task<IReadOnlyList<Tenant>> ITenantRepository.GetAllActiveAsync(
        CancellationToken cancellationToken) =>
        await dbContext.Tenants
            .Where(t => t.Status == TenantStatus.Active)
            .ToListAsync(cancellationToken);

    // ITenantStore implementation — returns read-model summaries
    async Task<IReadOnlyList<TenantSummary>> ITenantStore.GetAllActiveAsync(
        CancellationToken cancellationToken)
    {
        var tenants = await dbContext.Tenants
            .Where(t => t.Status == TenantStatus.Active)
            .ToListAsync(cancellationToken);

        return tenants.Select(MapToSummary).ToList().AsReadOnly();
    }
    // ── Helpers ───────────────────────────────────────────────────────────

    private static TenantSummary MapToSummary(Tenant tenant) => new()
    {
        TenantId                 = new SharedKernelTenantId(tenant.Id.Value),
        Slug                     = tenant.Slug.Value,
        CompanyName              = tenant.CompanyName,
        Tier                     = tenant.Tier,
        DedicatedConnectionString = tenant.DedicatedConnectionString,
    };

    private void InvalidateCache(string slug)
    {
        cache.Remove($"tenant:slug:{slug}");
        // id-based cache entry will expire naturally
    }
}
