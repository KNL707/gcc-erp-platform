using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence;

/// <summary>
/// Builds a CrmDbContext on demand for an explicitly-supplied tenant slug.
/// Introduced specifically for LeadFitScoreEnrichmentConsumer (Track A, A2) —
/// the first CRM write path that runs outside an HTTP request. Existing
/// HTTP-path CRM repositories/handlers are UNTOUCHED and continue using
/// ambient AddDbContext&lt;CrmDbContext&gt; resolution, which works fine
/// inside a request (TenantResolutionMiddleware populates ITenantContext
/// before any handler runs). This resolver exists only for the consumer path,
/// matching AuditLogDbContextResolver's exact documented rationale.
/// </summary>
public interface ICrmDbContextResolver
{
    Task<CrmDbContext> CreateFor(string tenantSlug, CancellationToken ct = default);
}

public sealed class CrmDbContextResolver(
    ITenantConnectionResolver connectionResolver,
    ITenantStore tenantStore,
    ILoggerFactory loggerFactory)
    : ICrmDbContextResolver
{
    public async Task<CrmDbContext> CreateFor(string tenantSlug, CancellationToken ct = default)
    {
        var connString = connectionResolver.Resolve(tenantSlug, "crm");

        var tenant = await tenantStore.FindBySlugAsync(tenantSlug, ct)
            ?? throw new InvalidOperationException(
                $"CrmDbContextResolver.CreateFor: tenant slug '{tenantSlug}' does not " +
                "resolve to any Active/Readonly tenant via ITenantStore.");

        var opts = new DbContextOptionsBuilder<CrmDbContext>();
        opts.UseSqlServer(connString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", "crm"));

        opts.AddInterceptors(new PoolTenantConnectionInterceptor(
            new FixedResolvedTenantContext(tenant.TenantId, tenantSlug),
            loggerFactory.CreateLogger<PoolTenantConnectionInterceptor>()));

        return new CrmDbContext(opts.Options, new FixedSchemaResolver());
    }

    private sealed class FixedSchemaResolver : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => "crm";
    }

    private sealed class FixedResolvedTenantContext(TenantId tenantId, string tenantSlug) : ITenantContext
    {
        public TenantId CurrentTenantId => tenantId;
        public string CurrentTenantSlug => tenantSlug;
        public bool IsResolved => true;
    }
}