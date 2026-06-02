using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Multitenancy;

/// <summary>
/// Phase 2 Hybrid implementation of ITenantConnectionResolver.
/// Supports both Isolated-tier (Silo) and Standard-tier (Pool) tenants.
///
/// Isolated-tier tenants:
///   Returns the dedicated SQL Server connection string for each tenant.
///   Connection strings are resolved from ITenantStore (which reads from
///   Azure Key Vault via IConfiguration in production).
///
/// Standard-tier tenants:
///   Returns the shared pool connection string from IConfiguration["ConnectionStrings:Platform"].
///   Data isolation is enforced via Row-Level Security in the database.
///
/// Results are cached in-process for the lifetime of the application —
/// connection strings do not change without a redeployment.
///
/// ADR-001: Hybrid Silo + Pool model for Phase 2.
/// ADR-014: Azure SQL Managed Instance (SQL Server 2022).
/// </summary>
public sealed class HybridTenantConnectionResolver : ITenantConnectionResolver
{
    private readonly ITenantStore _tenantStore;
    private readonly IConfiguration _configuration;
    private readonly IMemoryCache _cache;
    private readonly ILogger<HybridTenantConnectionResolver> _logger;

    // Cache connection strings for 1 hour — they only change on redeployment
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(1);

    /// <summary>Initialises the resolver.</summary>
    public HybridTenantConnectionResolver(
        ITenantStore tenantStore,
        IConfiguration configuration,
        IMemoryCache cache,
        ILogger<HybridTenantConnectionResolver> logger)
    {
        _tenantStore = tenantStore;
        _configuration = configuration;
        _cache = cache;
        _logger = logger;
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

        string connectionString = tenant.Tier switch
        {
            TenantTier.Isolated => ResolveIsolatedTierConnection(tenant, tenantSlug, contextName),
            TenantTier.Standard => ResolveStandardTierConnection(tenantSlug, contextName),
            _ => throw new InvalidOperationException(
                $"Unknown tenant tier '{tenant.Tier}' for tenant '{tenantSlug}'.")
        };

        _cache.Set(cacheKey, connectionString,
            new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = CacheDuration });

        _logger.LogDebug(
            "Connection string resolved and cached for tenant '{Slug}' ({Tier} tier) context '{Context}'.",
            tenantSlug, tenant.Tier, contextName);

        return connectionString;
    }

    /// <summary>
    /// Resolves the connection string for an Isolated-tier (Silo) tenant.
    /// </summary>
    private string ResolveIsolatedTierConnection(
        TenantSummary tenant,
        string tenantSlug,
        string contextName)
    {
        if (string.IsNullOrWhiteSpace(tenant.DedicatedConnectionString))
            throw new TenantConnectionNotFoundException(tenantSlug, contextName,
                $"Tenant '{tenantSlug}' is Isolated-tier but has no dedicated connection string. " +
                $"Check Azure Key Vault for key: connstr--{tenantSlug}--{contextName}");

        _logger.LogDebug("Isolated-tier tenant '{Slug}' using dedicated connection string.", tenantSlug);
        return tenant.DedicatedConnectionString;
    }

    /// <summary>
    /// Resolves the connection string for a Standard-tier (Pool) tenant.
    /// </summary>
    private string ResolveStandardTierConnection(string tenantSlug, string contextName)
    {
        var poolConnectionString = _configuration.GetConnectionString("Platform");

        if (string.IsNullOrWhiteSpace(poolConnectionString))
            throw new TenantConnectionNotFoundException(tenantSlug, contextName,
                $"Standard-tier tenant '{tenantSlug}' requires a shared pool connection string, " +
                $"but ConnectionStrings:Platform is not configured. " +
                $"Check appsettings.json or Azure Key Vault.");

        _logger.LogDebug(
            "Standard-tier tenant '{Slug}' using shared pool connection string.", tenantSlug);
        return poolConnectionString;
    }
}
