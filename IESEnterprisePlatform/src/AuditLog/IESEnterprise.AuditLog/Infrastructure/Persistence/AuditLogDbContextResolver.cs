using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.AuditLog.Infrastructure.Persistence;

/// <summary>
/// Builds an AuditLogDbContext on demand for an explicitly-supplied tenant slug.
/// Exists because AuditLog is written to from BOTH HTTP request handlers (where
/// ITenantContext is populated by TenantResolutionMiddleware) AND background
/// MassTransit consumers (where there is no HTTP request, no middleware, and no
/// ambient tenant at all). Using AddDbContext + ambient ITenantContext.CurrentTenantSlug
/// at DI-resolution time throws InvalidOperationException the moment a consumer
/// resolves the context outside a request — confirmed in production. This
/// resolver removes that dependency entirely; the caller is responsible for
/// knowing the tenant slug, which every caller into AuditLog already does.
/// </summary>
public interface IAuditLogDbContextResolver
{
    Task<AuditLogDbContext> CreateFor(string tenantSlug, CancellationToken ct = default);
}

public sealed class AuditLogDbContextResolver(
    ITenantConnectionResolver connectionResolver,
    ITenantStore tenantStore,
    ILoggerFactory loggerFactory)
    : IAuditLogDbContextResolver
{
    public async Task<AuditLogDbContext> CreateFor(string tenantSlug, CancellationToken ct = default)
    {
        var connString = connectionResolver.Resolve(tenantSlug, "audit");

        var tenant = await tenantStore.FindBySlugAsync(tenantSlug, ct)
            ?? throw new InvalidOperationException(
                $"AuditLogDbContextResolver.CreateFor: tenant slug '{tenantSlug}' does not " +
                "resolve to any Active/Readonly tenant via ITenantStore. Cannot construct " +
                "AuditLogDbContext without a real TenantId for SESSION_CONTEXT.");

        var opts = new DbContextOptionsBuilder<AuditLogDbContext>();
        opts.UseSqlServer(connString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", "audit"));

        opts.AddInterceptors(new PoolTenantConnectionInterceptor(
            new FixedResolvedTenantContext(tenant.TenantId, tenantSlug),
            loggerFactory.CreateLogger<PoolTenantConnectionInterceptor>()));

        return new AuditLogDbContext(opts.Options, new FixedSchemaResolver());
    }

    private sealed class FixedSchemaResolver : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => "audit";
    }

    // Replaces the previous slug-only fixed context — now carries a real
    // TenantId, resolved via ITenantStore above, so PoolTenantConnectionInterceptor
    // has something real to set SESSION_CONTEXT to.
    private sealed class FixedResolvedTenantContext(TenantId tenantId, string tenantSlug) : ITenantContext
    {
        public TenantId CurrentTenantId => tenantId;
        public string CurrentTenantSlug => tenantSlug;
        public bool IsResolved => true;
    }
}