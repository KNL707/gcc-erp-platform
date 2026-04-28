using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Phase 1 Silo implementation of ITenantConnectionResolver.
/// Returns the dedicated SQL Server connection string for each tenant.
///
/// Connection strings are resolved from ITenantStore (which reads from
/// Azure Key Vault via IConfiguration in production).
/// Results are cached in-process for the lifetime of the application —
/// connection strings do not change without a redeployment.
///
/// ADR-001: Silo model is the Phase 1 default for all tenants.
/// ADR-014: Azure SQL Managed Instance (SQL Server 2022).
/// </summary>
public sealed class SiloTenantConnectionResolver : ITenantConnectionResolver
{
    private readonly ITenantStore _tenantStore;
    private readonly IMemoryCache _cache;
    private readonly ILogger<SiloTenantConnectionResolver> _logger;

    // Cache connection strings for 1 hour — they only change on redeployment
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(1);

    /// <summary>Initialises the resolver.</summary>
    public SiloTenantConnectionResolver(
        ITenantStore tenantStore,
        IMemoryCache cache,
        ILogger<SiloTenantConnectionResolver> logger)
    {
        _tenantStore = tenantStore;
        _cache       = cache;
        _logger      = logger;
    }

    /// <inheritdoc />
    public string Resolve(string tenantSlug, string contextName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantSlug);
        ArgumentException.ThrowIfNullOrWhiteSpace(contextName);

        var cacheKey = $"connstr:{tenantSlug}:{contextName}";

        if (_cache.TryGetValue(cacheKey, out string? cached) && cached is not null)
            return cached;

        // Synchronous resolution required — DbContext construction is synchronous.
        // ITenantStore.FindBySlugAsync is called with .GetAwaiter().GetResult()
        // only here in the resolver — never in domain or application code.
        var tenant = _tenantStore
            .FindBySlugAsync(tenantSlug)
            .GetAwaiter()
            .GetResult();

        if (tenant is null)
            throw new TenantConnectionNotFoundException(tenantSlug, contextName,
                $"Tenant '{tenantSlug}' was not found in the tenant store.");

        if (tenant.Tier != TenantTier.Isolated)
            throw new InvalidOperationException(
                $"SiloTenantConnectionResolver cannot resolve connections for " +
                $"Standard-tier tenant '{tenantSlug}'. " +
                $"Use HybridTenantConnectionResolver for mixed-tier deployments.");

        if (string.IsNullOrWhiteSpace(tenant.DedicatedConnectionString))
            throw new TenantConnectionNotFoundException(tenantSlug, contextName,
                $"Tenant '{tenantSlug}' is Isolated-tier but has no dedicated connection string. " +
                $"Check Azure Key Vault for key: connstr--{tenantSlug}--{contextName}");

        _cache.Set(cacheKey, tenant.DedicatedConnectionString,
            new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = CacheDuration });

        _logger.LogDebug(
            "Connection string resolved and cached for tenant '{Slug}' context '{Context}'.",
            tenantSlug, contextName);

        return tenant.DedicatedConnectionString;
    }
}
