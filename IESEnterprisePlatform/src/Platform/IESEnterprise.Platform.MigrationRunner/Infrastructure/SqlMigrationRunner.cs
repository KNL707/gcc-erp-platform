using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.EnterpriseStructure.Infrastructure.Persistence;
using IESEnterprise.FinancialLedger.Infrastructure.Persistence;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using IESEnterprise.Platform.Provisioning.Infrastructure;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SharedKernelTenantId = IESEnterprise.Platform.SharedKernel.Domain.ValueObjects.TenantId;

namespace IESEnterprise.Platform.MigrationRunner.Infrastructure;

/// <summary>
/// Creates an IMigrationRunner for a given tenant slug + context short name.
/// Lives only in Platform.MigrationRunner — this is deliberately NOT registered
/// in the API host (see ProvisioningExtensions.cs comment).
/// </summary>
public sealed class SqlMigrationRunnerFactory(
    ITenantRepository tenantRepository,
    ILoggerFactory loggerFactory) : IMigrationRunnerFactory
{
    public IMigrationRunner Create(string tenantSlug, string contextName) =>
        new SqlMigrationRunner(
            tenantSlug,
            contextName,
            tenantRepository,
            loggerFactory.CreateLogger<SqlMigrationRunner>());
}

/// <summary>
/// Runs EF Core migrations for a single tenant-context combination against that
/// tenant's real dedicated database.
///
/// Resolves the connection string via ITenantRepository (NOT ITenantStore) —
/// ITenantStore.FindBySlugAsync filters to TenantStatus.Active only, but at the
/// point migrations run the tenant is still Provisioning (MarkActive() hasn't
/// been called yet), so that lookup would always return null here.
///
/// Constructs each context's DbContext directly using rule 5.3's fixed
/// constructor shape (DbContextOptions, ITenantSchemaResolver, ITenantContext),
/// the same shape every per-context design-time factory already uses — this is
/// the identical pattern applied for real runtime migration instead of design-time
/// tooling. MigrateAsync() only calls Database.MigrateAsync(), which doesn't
/// execute tenant-scoped queries, so a lightweight ITenantContext carrying the
/// real tenant's id/slug (not a Guid.Empty design-time placeholder) is sufficient.
/// </summary>
internal sealed class SqlMigrationRunner(
    string tenantSlug,
    string contextName,
    ITenantRepository tenantRepository,
    ILogger<SqlMigrationRunner> logger) : IMigrationRunner
{
    public async Task MigrateAsync(CancellationToken cancellationToken = default)
    {
        if (!ContextRegistry.IsRegistered(contextName))
            throw new ArgumentException(
                $"Context '{contextName}' is not registered in ContextRegistry.", nameof(contextName));

        var tenant = await tenantRepository.FindBySlugAsync(new TenantSlug(tenantSlug), cancellationToken)
            ?? throw new InvalidOperationException($"Tenant '{tenantSlug}' was not found.");

        var connectionString = tenant.DedicatedConnectionString
            ?? throw new InvalidOperationException(
                $"Tenant '{tenantSlug}' has no DedicatedConnectionString — cannot migrate.");

        var schema = ContextRegistry.GetSchema(contextName);
        var schemaResolver = new FixedSchemaResolver(schema);
        var tenantContext = new RuntimeTenantContext(tenant.Id.Value, tenantSlug);

        logger.LogInformation(
            "Migrating tenant {Slug}, context {Context} (schema {Schema})...",
            tenantSlug, contextName, schema);

        await using DbContext context = contextName switch
        {
            // 1 arg — no schema resolver at all; schema is set per-entity in its configs.
            "enterprise" => new EnterpriseStructureDbContext(
                BuildOptions<EnterpriseStructureDbContext>(connectionString, schema)),

            // 3 args — options, schemaResolver, tenantContext.
            "security" => new SecurityDbContext(
                BuildOptions<SecurityDbContext>(connectionString, schema), schemaResolver, tenantContext),

            // 2 args — options, schemaResolver only.
            "ledger" => new LedgerDbContext(
                BuildOptions<LedgerDbContext>(connectionString, schema), schemaResolver),

            // 2 args — options, schemaResolver only.
            "crm" => new CrmDbContext(
                BuildOptions<CrmDbContext>(connectionString, schema), schemaResolver),

            // 2 args — options, schemaResolver only.
            "sales" => new SalesDbContext(
                BuildOptions<SalesDbContext>(connectionString, schema), schemaResolver),

            // 3 args — options, schemaResolver, tenantContext.
            "marketing" => new MarketingDbContext(
                BuildOptions<MarketingDbContext>(connectionString, schema), schemaResolver, tenantContext),

            _ => throw new ArgumentException(
                $"Context '{contextName}' is registered in ContextRegistry but not wired for " +
                "migration in SqlMigrationRunner. Add a case here when a new Phase 1 context ships.",
                nameof(contextName))
        };

        await context.Database.MigrateAsync(cancellationToken);

        logger.LogInformation(
            "Migration complete: tenant {Slug}, context {Context}.", tenantSlug, contextName);
    }

    private static DbContextOptions<T> BuildOptions<T>(string connectionString, string schema)
        where T : DbContext
    {
        var builder = new DbContextOptionsBuilder<T>();
        builder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", schema));
        return builder.Options;
    }

    // ── Minimal ITenantSchemaResolver / ITenantContext for runtime migration ──
    // Same shape as the private nested classes each per-context XxxDbContextFactory
    // already declares for design-time tooling (rule 5.3) — duplicated here as
    // standalone internal classes since those are private to their own factories
    // and can't be reused across project boundaries.

    private sealed class FixedSchemaResolver(string schema) : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => schema;
    }

    private sealed class RuntimeTenantContext(Guid tenantId, string tenantSlug) : ITenantContext
    {
        public SharedKernelTenantId CurrentTenantId => new(tenantId);
        public string CurrentTenantSlug => tenantSlug;
        public bool IsResolved => true;
    }
}