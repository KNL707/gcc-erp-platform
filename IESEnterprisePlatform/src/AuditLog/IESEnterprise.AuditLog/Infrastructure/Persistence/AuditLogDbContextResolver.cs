using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;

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
    AuditLogDbContext CreateFor(string tenantSlug);
}

public sealed class AuditLogDbContextResolver(ITenantConnectionResolver connectionResolver)
    : IAuditLogDbContextResolver
{
    public AuditLogDbContext CreateFor(string tenantSlug)
    {
        var connString = connectionResolver.Resolve(tenantSlug, "audit");

        var opts = new DbContextOptionsBuilder<AuditLogDbContext>();
        opts.UseSqlServer(connString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", "audit"));

        return new AuditLogDbContext(opts.Options, new FixedSchemaResolver());
    }

    private sealed class FixedSchemaResolver : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => "audit";
    }
}