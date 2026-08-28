using IESEnterprise.Platform.Provisioning.Application.Ports;
using IESEnterprise.Platform.Provisioning.Domain.DomainEvents;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Messaging;

/// <summary>
/// Reacts to TenantApproved by beginning provisioning. Does not run
/// migrations directly — TenantMigrationOrchestrator/IMigrationRunnerFactory
/// are deliberately not registered in the API host (see ProvisioningExtensions.cs).
/// BeginProvisioning() raises TenantProvisioningStarted via the outbox, which the
/// separate MigrationRunner worker process consumes (TenantProvisioningStartedConsumer)
/// to actually run migrations and, presumably, call MarkActive() — see that file
/// for confirmation before assuming this hands off cleanly.
///
/// P3 CORRECTION (this session — do not revert without re-reading the P3
/// investigation notes): the original plan for this fix assumed Isolated-tier
/// tenants needed a per-context connstr--{slug}--{context} secret written to
/// IKeyVaultService for every ContextRegistry.Phase1 context, mirroring how
/// clarionsphere's missing "audit" secret was originally diagnosed. That
/// diagnosis does not match what the connection-resolution code actually does:
/// HybridTenantConnectionResolver.ResolveIsolatedTierConnection and
/// AuditLogDbContextResolver both resolve purely from
/// Tenant.DedicatedConnectionString — a single column on the Tenant aggregate —
/// and ignore contextName entirely for Isolated tier. IKeyVaultService is not
/// in this read path at all (it appears to back SSO client secrets instead,
/// per GetTenantExternalIdentityProviderQuery's comment and the
/// Sso_ClientSecretRef column). The real, simpler fix is: provision the
/// dedicated database and set DedicatedConnectionString on the Tenant
/// aggregate before BeginProvisioning() — nothing else is required for every
/// context (including audit) to resolve correctly, since they all share the
/// one connection string, one database, many schemas (ADR-001 silo model).
/// </summary>
public sealed class TenantApprovedConsumer(
    ITenantRepository tenantRepository,
    IIsolatedDatabaseProvisioner databaseProvisioner,
    ILogger<TenantApprovedConsumer> logger) : IConsumer<TenantApproved>
{
    public async Task Consume(ConsumeContext<TenantApproved> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        var tenant = await tenantRepository.FindByIdAsync(message.TenantId, ct);
        if (tenant is null)
        {
            logger.LogWarning(
                "TenantApprovedConsumer: tenant {TenantId} not found — skipping.",
                message.TenantId.Value);
            return;
        }

        if (tenant.ProvisioningStatus != Domain.Aggregates.ProvisioningStatus.Approved)
        {
            logger.LogInformation(
                "TenantApprovedConsumer: tenant {Slug} is no longer Approved (now {Status}) — " +
                "skipping stale message.", tenant.Slug.Value, tenant.ProvisioningStatus);
            return;
        }

        string? dedicatedConnectionString = null;

        if (tenant.Tier == IESEnterprise.Platform.Multitenancy.TenantTier.Isolated)
        {
            // Idempotent — safe on MassTransit redelivery. If the database
            // already exists (e.g. a prior attempt got this far before a
            // later step failed), ProvisionDatabaseAsync returns the same
            // connection string rather than erroring or duplicating.
            dedicatedConnectionString =
                await databaseProvisioner.ProvisionDatabaseAsync(tenant.Slug.Value, ct);

            logger.LogInformation(
                "TenantApprovedConsumer: dedicated database provisioned for Isolated tenant {Slug}.",
                tenant.Slug.Value);
        }

        tenant.BeginProvisioning(dedicatedConnectionString);
        await tenantRepository.UpdateAsync(tenant, ct);

        logger.LogInformation(
            "TenantApprovedConsumer: tenant {Slug} moved to Provisioning — handing off to MigrationRunner.",
            tenant.Slug.Value);
    }
}