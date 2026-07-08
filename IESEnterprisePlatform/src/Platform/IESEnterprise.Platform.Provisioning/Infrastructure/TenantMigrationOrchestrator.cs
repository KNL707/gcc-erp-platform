using System.Collections.Concurrent;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Provisioning.Infrastructure;

/// <summary>
/// Runs EF Core migrations for all active tenant databases in parallel.
/// Non-negotiable with the Silo tenancy model — sequential migration
/// across 20+ tenants in a deployment window is unacceptable.
///
/// ADR-010: TenantMigrationOrchestrator is non-negotiable.
///
/// Usage (CLI entry point in Platform.MigrationRunner):
///   await orchestrator.MigrateAllAsync("crm", cancellationToken);
///   await orchestrator.MigrateAllAsync(null, cancellationToken); // all contexts
///
/// Usage (single tenant — called during ProvisioningJob):
///   await orchestrator.MigrateTenantAsync(tenantSlug, null, cancellationToken);
/// </summary>
public sealed class TenantMigrationOrchestrator(
    ITenantRepository tenantRepository,
    IMigrationRunnerFactory runnerFactory,
    ILogger<TenantMigrationOrchestrator> logger)
{
    // Conservative for Silo — each tenant has a separate DB connection
    private const int MaxParallelism = 8;

    /// <summary>
    /// Migrates all active tenant databases.
    /// </summary>
    /// <param name="contextFilter">
    /// When specified, migrates only the named context (e.g. "crm").
    /// When null, migrates all registered contexts.
    /// </param>
    public async Task MigrateAllAsync(
        string? contextFilter = null,
        CancellationToken cancellationToken = default)
    {
        var tenants = await tenantRepository.GetAllActiveAsync(cancellationToken);
        var contexts = contextFilter is null
            ? ContextRegistry.Phase1.ToList()
            : [contextFilter];

        logger.LogInformation(
            "Starting migration for {TenantCount} tenants, {ContextCount} contexts.",
            tenants.Count, contexts.Count);

        var results = new ConcurrentBag<MigrationResult>();

        await Parallel.ForEachAsync(tenants,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = MaxParallelism,
                CancellationToken = cancellationToken
            },
            async (tenant, ct) =>
            {
                foreach (var context in contexts)
                {
                    var result = await MigrateSingleAsync(tenant, context, ct);
                    results.Add(result);
                }
            });

        var failures = results.Where(r => !r.Success).ToList();

        if (failures.Count > 0)
        {
            foreach (var f in failures)
                logger.LogError(
                    "Migration failed: Tenant={Slug} Context={Context} Error={Error}",
                    f.TenantSlug, f.ContextName, f.Error);

            throw new MigrationPartialFailureException(failures);
        }

        logger.LogInformation(
            "Migration completed successfully for {Count} tenant-context combinations.",
            results.Count);
    }

    private async Task<MigrationResult> MigrateSingleAsync(Tenant tenant, string context, CancellationToken ct)
        => await MigrateSingleAsync(new TenantStub(tenant.GetSlug()), context, ct);

    /// <summary>
    /// Migrates all contexts for a single tenant.
    /// Called during ProvisioningJob to set up a new tenant's schemas.
    /// </summary>
    public async Task MigrateTenantAsync(
        string tenantSlug,
        string? contextFilter = null,
        CancellationToken cancellationToken = default)
    {
        var contexts = contextFilter is null
            ? ContextRegistry.Phase1.ToList()
            : [contextFilter];

        var tenantStub = new TenantStub(tenantSlug);
        var results = new List<MigrationResult>();

        foreach (var context in contexts)
        {
            var result = await MigrateSingleAsync(tenantStub, context, cancellationToken);
            results.Add(result);

            if (!result.Success)
            {
                logger.LogError(
                    "Provisioning migration failed: Tenant={Slug} Context={Context} Error={Error}",
                    tenantSlug, context, result.Error);

                throw new MigrationPartialFailureException([result]);
            }
        }

        logger.LogInformation(
            "Tenant {Slug} migrations completed for {Count} contexts.",
            tenantSlug, results.Count);
    }

    private async Task<MigrationResult> MigrateSingleAsync(
        ITenantSlugProvider tenant,
        string contextName,
        CancellationToken cancellationToken)
    {
        try
        {
            var runner = runnerFactory.Create(tenant.Slug, contextName);
            await runner.MigrateAsync(cancellationToken);
            return MigrationResult.Ok(tenant.Slug, contextName);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Migration error: Tenant={Slug} Context={Context}",
                tenant.Slug, contextName);
            return MigrationResult.Failed(tenant.Slug, contextName, ex.Message);
        }
    }

    // Helper to use Tenant aggregate and plain slug string uniformly
    private interface ITenantSlugProvider { string Slug { get; } }

    private sealed class TenantStub(string slug) : ITenantSlugProvider
    {
        public string Slug => slug;
    }
}

// Extension so Tenant implements ITenantSlugProvider inline
file static class TenantExtensions
{
    public static string GetSlug(this Tenant tenant) => tenant.Slug.Value;
}

/// <summary>Result of a single tenant-context migration attempt.</summary>
public sealed record MigrationResult
{
    public string TenantSlug { get; init; } = string.Empty;
    public string ContextName { get; init; } = string.Empty;
    public bool Success { get; init; }
    public string? Error { get; init; }

    public static MigrationResult Ok(string slug, string context) => new()
    { TenantSlug = slug, ContextName = context, Success = true };

    public static MigrationResult Failed(string slug, string context, string error) => new()
    { TenantSlug = slug, ContextName = context, Success = false, Error = error };
}

/// <summary>
/// Thrown when one or more tenant migrations fail during deployment.
/// Presence of this exception halts the CI/CD pipeline.
/// </summary>
public sealed class MigrationPartialFailureException(IReadOnlyList<MigrationResult> failures)
    : Exception($"Migration failed for {failures.Count} tenant-context combination(s).")
{
    public IReadOnlyList<MigrationResult> Failures { get; } = failures;
}

/// <summary>
/// Factory that creates a migration runner for a specific tenant and context.
/// Implemented in Platform.MigrationRunner console project.
/// </summary>
public interface IMigrationRunnerFactory
{
    IMigrationRunner Create(string tenantSlug, string contextName);
}

/// <summary>Runs EF Core migrations for a single tenant-context combination.</summary>
public interface IMigrationRunner
{
    Task MigrateAsync(CancellationToken cancellationToken = default);
}