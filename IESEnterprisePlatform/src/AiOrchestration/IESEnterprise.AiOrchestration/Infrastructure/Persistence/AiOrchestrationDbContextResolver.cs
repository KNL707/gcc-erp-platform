using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.AiOrchestration.Infrastructure.Persistence;

/// <summary>
/// Builds an AiOrchestrationDbContext on demand for an explicitly-supplied
/// tenant slug — same rationale as AuditLogDbContextResolver: this schema is
/// written to from both HTTP handlers and (eventually, AG5) background
/// consumers with no ambient ITenantContext. Mirrors that resolver exactly.
/// </summary>
public interface IAiOrchestrationDbContextResolver
{
    Task<AiOrchestrationDbContext> CreateFor(string tenantSlug, CancellationToken ct = default);
}

public sealed class AiOrchestrationDbContextResolver(
    ITenantConnectionResolver connectionResolver,
    ITenantStore tenantStore,
    ILoggerFactory loggerFactory)
    : IAiOrchestrationDbContextResolver
{
    public async Task<AiOrchestrationDbContext> CreateFor(string tenantSlug, CancellationToken ct = default)
    {
        var connString = connectionResolver.Resolve(tenantSlug, "aiorch");

        var tenant = await tenantStore.FindBySlugAsync(tenantSlug, ct)
            ?? throw new InvalidOperationException(
                $"AiOrchestrationDbContextResolver.CreateFor: tenant slug '{tenantSlug}' does not " +
                "resolve to any Active/Readonly tenant via ITenantStore. Cannot construct " +
                "AiOrchestrationDbContext without a real TenantId for SESSION_CONTEXT.");

        var opts = new DbContextOptionsBuilder<AiOrchestrationDbContext>();
        opts.UseSqlServer(connString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", "aiorch"));

        opts.AddInterceptors(new PoolTenantConnectionInterceptor(
            new FixedResolvedTenantContext(tenant.TenantId, tenantSlug),
            loggerFactory.CreateLogger<PoolTenantConnectionInterceptor>()));

        return new AiOrchestrationDbContext(opts.Options, new FixedSchemaResolver());
    }

    private sealed class FixedSchemaResolver : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => "aiorch";
    }

    private sealed class FixedResolvedTenantContext(TenantId tenantId, string tenantSlug) : ITenantContext
    {
        public TenantId CurrentTenantId => tenantId;
        public string CurrentTenantSlug => tenantSlug;
        public bool IsResolved => true;
    }
}