using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using MassTransit;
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
///
/// CORRECTED (Session 3): AddAsync/UpdateAsync now use MassTransit's real EF Core
/// Bus Outbox (IPublishEndpoint, Publish() called BEFORE SaveChangesAsync) rather
/// than a hand-rolled post-save dispatcher. Api/Program.cs already configures
/// x.AddEntityFrameworkOutbox&lt;PlatformDbContext&gt;(o => { o.UseSqlServer(); o.UseBusOutbox(); })
/// against this exact DbContext — publishing through IPublishEndpoint in the same
/// scope stages the outbox row atomically in the same transaction as the Tenant
/// row, then a background delivery service sends it. A prior version of this file
/// used a custom IOutboxDispatcher that published directly via IBus.Publish() AFTER
/// SaveChangesAsync — non-atomic, and redundant with the outbox already wired here.
/// That was a mistake; this replaces it.
/// </summary>
public sealed class SqlServerTenantRepository(
    PlatformDbContext dbContext,
    IMemoryCache cache,
    IPublishEndpoint publishEndpoint) : ITenantRepository, ITenantStore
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

        // Publish BEFORE SaveChangesAsync — the Bus Outbox middleware intercepts
        // these and stages them as OutboxMessage rows in the SAME transaction as
        // the Tenant insert below. Must pass the runtime type explicitly since
        // domainEvent is statically typed as IDomainEvent.
        foreach (var domainEvent in tenant.DomainEvents)
            await publishEndpoint.Publish(domainEvent, domainEvent.GetType(), cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        tenant.ClearDomainEvents();

        InvalidateCache(tenant.Slug.Value);
    }

    public async Task UpdateAsync(
        Tenant tenant, CancellationToken cancellationToken = default)
    {
        foreach (var domainEvent in tenant.DomainEvents)
            await publishEndpoint.Publish(domainEvent, domainEvent.GetType(), cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        tenant.ClearDomainEvents();

        InvalidateCache(tenant.Slug.Value);
    }

    public async Task<IReadOnlyList<Tenant>> GetAllActiveAsync(
        CancellationToken cancellationToken = default) =>
        await dbContext.Tenants
            .Where(t => t.Status == TenantStatus.Active)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Tenant>> GetByProvisioningStatusAsync(
        ProvisioningStatus status, CancellationToken cancellationToken = default) =>
        await dbContext.Tenants
            .Where(t => t.ProvisioningStatus == status)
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
        (t.Status == TenantStatus.Active || t.Status == TenantStatus.Readonly || t.Status == TenantStatus.Suspended || t.Status == TenantStatus.Provisioning),
        cancellationToken);

        if (tenant is null)
            return null;

        var summary = MapToSummary(tenant);
        cache.Set(cacheKey, summary,
            new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = CacheDuration });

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
        (t.Status == TenantStatus.Active || t.Status == TenantStatus.Readonly || t.Status == TenantStatus.Suspended),
        cancellationToken);

        if (tenant is null)
            return null;

        var summary = MapToSummary(tenant);
        cache.Set(cacheKey, summary,
            new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = CacheDuration });

        return summary;
    }

    // ITenantStore implementation — returns read-model summaries
    // NOTE: deliberately NOT widened to include Suspended, unlike the two
    // FindByXAsync methods above. This backs TenantMigrationOrchestrator and
    // any other "all active tenants" caller — a suspended tenant should not
    // appear in bulk/active-tenant operations, only in direct single-tenant
    // lookups (where the middleware specifically needs to tell 403 from 404).
    async Task<IReadOnlyList<TenantSummary>> ITenantStore.GetAllActiveAsync(
        CancellationToken cancellationToken)
    {
        var tenants = await dbContext.Tenants
            .Where(t => t.Status == TenantStatus.Active || t.Status == TenantStatus.Readonly)
            .ToListAsync(cancellationToken);

        return tenants.Select(MapToSummary).ToList().AsReadOnly();
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    private static TenantSummary MapToSummary(Tenant tenant) => new()
    {
        TenantId = new SharedKernelTenantId(tenant.Id.Value),
        Slug = tenant.Slug.Value,
        CompanyName = tenant.CompanyName,
        Tier = tenant.Tier,
        DedicatedConnectionString = tenant.DedicatedConnectionString,
        Status = tenant.Status switch
        {
            TenantStatus.Active => TenantSummaryStatus.Active,
            TenantStatus.Readonly => TenantSummaryStatus.Readonly,
            TenantStatus.Suspended => TenantSummaryStatus.Suspended,
            TenantStatus.Provisioning => TenantSummaryStatus.Provisioning,
            _ => throw new InvalidOperationException(
                $"Tenant '{tenant.Id}' with status '{tenant.Status}' should have been filtered " +
                "out of the query before reaching MapToSummary — only Active/Readonly/Suspended are mappable."),
        },
    };

    private void InvalidateCache(string slug)
    {
        cache.Remove($"tenant:slug:{slug}");
        // id-based cache entry will expire naturally
    }

    public async Task<IReadOnlyList<Tenant>> GetAllAsync(CancellationToken cancellationToken = default) =>
    await dbContext.Tenants.ToListAsync(cancellationToken);
}