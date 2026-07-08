using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using IESEnterprise.Platform.Provisioning.Infrastructure.Archival;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Messaging;

/// <summary>
/// Fires 30 days after a Tenant was suspended (see TenantSuspendedConsumer).
///
/// IMPORTANT GUARD: re-checks the Tenant's current status before archiving.
/// MassTransit's delayed-exchange scheduler does not support trivially cancelling
/// an already-scheduled message just because the tenant was reactivated in the
/// meantime — this consumer is the actual cancellation point. If the tenant is
/// no longer Suspended (reactivated, or already deprovisioned), the archive is
/// skipped rather than blindly executed.
/// </summary>
public sealed class ArchiveTenantAfterGracePeriodConsumer(
    ITenantRepository tenantRepository,
    IArchiveExportService archiveExportService,
    ILogger<ArchiveTenantAfterGracePeriodConsumer> logger)
    : IConsumer<ArchiveTenantAfterGracePeriod>
{
    public async Task Consume(ConsumeContext<ArchiveTenantAfterGracePeriod> context)
    {
        var message = context.Message;

        var tenant = await tenantRepository.FindByIdAsync(
            new TenantId(message.TenantId), context.CancellationToken);

        if (tenant is null)
        {
            logger.LogWarning(
                "Tenant {TenantId} no longer exists at grace-period expiry — skipping archive.",
                message.TenantId);
            return;
        }

        if (tenant.Status != TenantStatus.Suspended)
        {
            logger.LogInformation(
                "Tenant {TenantId} ('{Slug}') status is now '{Status}' — was Suspended when " +
                "archival was scheduled 30 days ago, but has since changed. Skipping archive.",
                message.TenantId, message.TenantSlug, tenant.Status);
            return;
        }

        await archiveExportService.ExportAsync(tenant.Id, tenant.Slug.Value, context.CancellationToken);
    }
}
