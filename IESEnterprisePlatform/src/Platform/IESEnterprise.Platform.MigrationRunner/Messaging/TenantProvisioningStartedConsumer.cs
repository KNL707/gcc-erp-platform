using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.DomainEvents;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Infrastructure;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.MigrationRunner.Messaging;

/// <summary>
/// Consumes TenantProvisioningStarted and runs the real schema migrations via
/// TenantMigrationOrchestrator, then marks the tenant Active.
///
/// Deliberately lives HERE, in Platform.MigrationRunner, not in
/// Platform.Provisioning.Infrastructure — this is the only project with
/// IMigrationRunnerFactory registered (see ProvisioningExtensions.cs: "NOT
/// registered here to avoid DI validation errors in the API"). Session 3,
/// Option A: TenantApprovedConsumer (API process) only calls BeginProvisioning()
/// and stops; this consumer picks up from there in a process that actually has
/// the migration machinery.
///
/// IMPORTANT — this requires Platform.MigrationRunner to run as a persistent
/// listener holding an open MassTransit bus connection, not a one-shot CLI
/// invocation that exits after a single command. If MigrationRunner is
/// currently CLI-only (per ADR-010/Sprint history: "removed from DI in Sprint 10,
/// runs via CLI only"), it needs a hosted-service mode added — see the note
/// I've flagged separately; I don't have MigrationRunner's Program.cs to know
/// its current shape.
/// </summary>
public sealed class TenantProvisioningStartedConsumer(
    ITenantRepository tenantRepository,
    TenantMigrationOrchestrator orchestrator,
    ILogger<TenantProvisioningStartedConsumer> logger) : IConsumer<TenantProvisioningStarted>
{
    public async Task Consume(ConsumeContext<TenantProvisioningStarted> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        var tenant = await tenantRepository.FindByIdAsync(message.TenantId, ct);
        if (tenant is null)
        {
            logger.LogWarning(
                "TenantProvisioningStartedConsumer: tenant {TenantId} not found — skipping.",
                message.TenantId.Value);
            return;
        }

        if (tenant.ProvisioningStatus != ProvisioningStatus.Provisioning)
        {
            logger.LogInformation(
                "TenantProvisioningStartedConsumer: tenant {Slug} is no longer Provisioning " +
                "(now {Status}) — skipping stale message.",
                tenant.Slug.Value, tenant.ProvisioningStatus);
            return;
        }

        logger.LogInformation(
            "TenantProvisioningStartedConsumer: running migrations for tenant {Slug}.",
            tenant.Slug.Value);

        await orchestrator.MigrateTenantAsync(tenant.Slug.Value, contextFilter: null, ct);

        tenant.MarkActive();
        await tenantRepository.UpdateAsync(tenant, ct);

        logger.LogInformation(
            "TenantProvisioningStartedConsumer: tenant {Slug} provisioned and marked Active.",
            tenant.Slug.Value);
    }
}