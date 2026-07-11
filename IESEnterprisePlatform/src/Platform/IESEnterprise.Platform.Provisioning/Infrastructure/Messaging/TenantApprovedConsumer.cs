using IESEnterprise.Platform.Provisioning.Domain.DomainEvents;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Messaging;

/// <summary>
/// Reacts to TenantApproved by beginning provisioning ONLY. Does not run
/// migrations directly — TenantMigrationOrchestrator/IMigrationRunnerFactory
/// are deliberately not registered in the API host (see ProvisioningExtensions.cs).
/// BeginProvisioning() raises TenantProvisioningStarted via the outbox, which the
/// separate MigrationRunner worker process consumes (TenantProvisioningStartedConsumer)
/// to actually run migrations and, presumably, call MarkActive() — see that file
/// for confirmation before assuming this hands off cleanly.
/// </summary>
public sealed class TenantApprovedConsumer(
    ITenantRepository tenantRepository,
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

        string? dedicatedConnectionString = tenant.Tier == IESEnterprise.Platform.Multitenancy.TenantTier.Isolated
            ? throw new NotImplementedException(
                "Isolated-tier connection string provisioning not yet wired — " +
                "see TenantApprovedConsumer TODO.")
            : null;

        tenant.BeginProvisioning(dedicatedConnectionString);
        await tenantRepository.UpdateAsync(tenant, ct);

        logger.LogInformation(
            "TenantApprovedConsumer: tenant {Slug} moved to Provisioning — handing off to MigrationRunner.",
            tenant.Slug.Value);
    }
}