using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;

/// <summary>
/// Creates a SecurityDbContext for a specific tenant without requiring an
/// active HTTP request or ITenantContext. Used exclusively by startup seeders
/// (AdminUserSeeder) that run before any request is processed.
///
/// Registered as Transient (NOT Singleton) because ITenantConnectionResolver
/// is Scoped — a Singleton cannot consume a Scoped service (captive dependency).
/// AdminUserSeeder creates a scope first, resolves this factory within it, then
/// calls CreateForTenant().
/// </summary>
public sealed class SeededSecurityDbContextFactory
{
    private readonly IServiceProvider _serviceProvider;

    // Inject IServiceProvider (root or scoped) — resolve ITenantConnectionResolver
    // lazily per CreateForTenant() call to avoid the captive dependency error.
    public SeededSecurityDbContextFactory(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    /// <summary>
    /// Creates a SecurityDbContext scoped to the given tenant slug and ID.
    /// The caller is responsible for disposing the returned context.
    /// </summary>
    public SecurityDbContext CreateForTenant(string tenantSlug, TenantId tenantId)
    {
        // Resolve inside the call — ITenantConnectionResolver is Scoped, so it
        // must be resolved from a scope, not stored as a constructor dependency.
        var connectionResolver = _serviceProvider.GetRequiredService<ITenantConnectionResolver>();
        var connString = connectionResolver.Resolve(tenantSlug, "security");

        var opts = new DbContextOptionsBuilder<SecurityDbContext>();
        opts.UseSqlServer(connString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", "security"));

        var schemaResolver = new FixedSchemaResolver("security");
        var tenantContext = new SeededTenantContext(tenantId, tenantSlug);

        return new SecurityDbContext(opts.Options, schemaResolver, tenantContext);
    }

    // ── Private stubs ─────────────────────────────────────────────────────────

    private sealed class FixedSchemaResolver(string schema) : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => schema;
    }

    private sealed class SeededTenantContext(TenantId tenantId, string slug) : ITenantContext
    {
        public TenantId CurrentTenantId => tenantId;
        public string CurrentTenantSlug => slug;
        public bool IsResolved => true;
    }
}