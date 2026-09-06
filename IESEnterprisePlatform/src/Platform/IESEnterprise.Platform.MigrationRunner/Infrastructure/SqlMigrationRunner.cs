using IESEnterprise.ActivityLog.Infrastructure.Persistence;
using IESEnterprise.AuditLog.Infrastructure.Persistence;
using IESEnterprise.AiOrchestration.Infrastructure.Persistence;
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
    ITenantConnectionResolver connectionResolver,
    ILoggerFactory loggerFactory) : IMigrationRunnerFactory
{
    public IMigrationRunner Create(string tenantSlug, string contextName) =>
        new SqlMigrationRunner(
            tenantSlug,
            contextName,
            tenantRepository,
            connectionResolver,
            loggerFactory.CreateLogger<SqlMigrationRunner>());
}

/// <summary>
/// Runs EF Core migrations for a single tenant-context combination.
///
/// Connection string resolution goes through ITenantConnectionResolver
/// (HybridTenantConnectionResolver) instead of reading tenant.DedicatedConnectionString
/// directly — that field is only ever populated for Isolated-tier tenants;
/// Standard-tier tenants (the current default, per CreateTenantHandler) use the
/// shared pool connection string from ConnectionStrings:Platform. Reading
/// DedicatedConnectionString unconditionally here previously threw
/// "has no DedicatedConnectionString — cannot migrate" for every Standard-tier
/// tenant, since HybridTenantConnectionResolver's tier-aware fallback logic was
/// being bypassed entirely. This reuses that resolver instead of duplicating
/// (and getting wrong) a second copy of the same tier-selection logic.
///
/// Still resolves the TENANT ITSELF via ITenantRepository (NOT ITenantStore) —
/// ITenantStore.FindBySlugAsync filters to Active/Readonly/Suspended/Provisioning
/// only for a different reason (request-time gating); ITenantRepository has no
/// such status filter and is always safe to use for internal migration lookups.
///
/// Constructs each context's DbContext directly using rule 5.3's fixed
/// constructor shape (DbContextOptions, ITenantSchemaResolver, ITenantContext).
/// </summary>
internal sealed class SqlMigrationRunner(
    string tenantSlug,
    string contextName,
    ITenantRepository tenantRepository,
    ITenantConnectionResolver connectionResolver,
    ILogger<SqlMigrationRunner> logger) : IMigrationRunner
{
    public async Task MigrateAsync(CancellationToken cancellationToken = default)
    {
        if (!ContextRegistry.IsRegistered(contextName))
            throw new ArgumentException(
                $"Context '{contextName}' is not registered in ContextRegistry.", nameof(contextName));

        var tenant = await tenantRepository.FindBySlugAsync(new TenantSlug(tenantSlug), cancellationToken)
            ?? throw new InvalidOperationException($"Tenant '{tenantSlug}' was not found.");

        // Tier-aware resolution — dedicated connection for Isolated tier, shared
        // pool connection for Standard tier. Same resolver used everywhere else
        // in the codebase for this exact decision.
        var connectionString = connectionResolver.Resolve(tenantSlug, contextName);

        var schema = ContextRegistry.GetSchema(contextName);
        var schemaResolver = new FixedSchemaResolver(schema);
        var tenantContext = new RuntimeTenantContext(tenant.Id.Value, tenantSlug);

        logger.LogInformation(
            "Migrating tenant {Slug}, context {Context} (schema {Schema})...",
            tenantSlug, contextName, schema);

        await using DbContext context = contextName switch
        {
            "enterprise" => new EnterpriseStructureDbContext(
                BuildOptions<EnterpriseStructureDbContext>(connectionString, schema)),

            "security" => new SecurityDbContext(
                BuildOptions<SecurityDbContext>(connectionString, schema), schemaResolver, tenantContext),

            "ledger" => new LedgerDbContext(
                BuildOptions<LedgerDbContext>(connectionString, schema), schemaResolver),

            "crm" => new CrmDbContext(
                BuildOptions<CrmDbContext>(connectionString, schema), schemaResolver),

            "sales" => new SalesDbContext(
                BuildOptions<SalesDbContext>(connectionString, schema), schemaResolver),

            "marketing" => new MarketingDbContext(
                BuildOptions<MarketingDbContext>(connectionString, schema), schemaResolver, tenantContext),

            // FIXED — "audit" was registered in ContextRegistry.Phase1 (just added) but
            // had no case here, meaning it would throw the guard below for every tenant.
            // AuditLogDbContext's constructor takes just (options, schemaResolver) — same
            // shape as ledger/crm/sales, no tenantContext needed.
            "audit" => new AuditLogDbContext(
                BuildOptions<AuditLogDbContext>(connectionString, schema), schemaResolver),
            "aiorch" => new AiOrchestrationDbContext(
                 BuildOptions<AiOrchestrationDbContext>(connectionString, schema), schemaResolver),
                        
            // ADDED — "activitylog" registered in ContextRegistry.Phase1 (Productivity
            // Gap Closure Plan, Track 1) but had no case here until now. Same shape as
            // crm/ledger/sales/audit: (options, schemaResolver), no tenantContext.
            // Missing this case is exactly the failure mode that silently skipped
            // "audit" for every tenant before it was fixed above — R.7's third
            // registration point, now closed for activitylog.
            "activitylog" => new ActivityLogDbContext(
                BuildOptions<ActivityLogDbContext>(connectionString, schema), schemaResolver),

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