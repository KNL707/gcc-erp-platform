using System.Net;
using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.DomainEvents;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Messaging;

public sealed class TenantSubmittedForApprovalConsumer(
    ITenantRepository tenantRepository,
    ILogger<TenantSubmittedForApprovalConsumer> logger) : IConsumer<TenantSubmittedForApproval>
{
    public async Task Consume(ConsumeContext<TenantSubmittedForApproval> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        var tenant = await tenantRepository.FindByIdAsync(message.TenantId, ct);
        if (tenant is null)
        {
            logger.LogWarning(
                "TenantSubmittedForApprovalConsumer: tenant {TenantId} not found — skipping.",
                message.TenantId.Value);
            return;
        }

        if (tenant.ProvisioningStatus != ProvisioningStatus.PendingApproval)
        {
            logger.LogInformation(
                "TenantSubmittedForApprovalConsumer: tenant {Slug} is no longer PendingApproval " +
                "(now {Status}) — skipping stale message.",
                tenant.Slug.Value, tenant.ProvisioningStatus);
            return;
        }

        if (tenant.CustomDomain is not null)
        {
            var domain = tenant.CustomDomain.Value;
            var dnsPassed = await CheckDnsAsync(domain, ct);

            tenant.RecordComplianceCheck(
                ComplianceCheckType.DnsResolution,
                dnsPassed ? ComplianceCheckStatus.Passed : ComplianceCheckStatus.Failed,
                dnsPassed
                    ? $"'{domain}' resolved successfully."
                    : $"'{domain}' did not resolve — verify DNS records before approving.");
        }
        else
        {
            tenant.RecordComplianceCheck(
                ComplianceCheckType.DnsResolution,
                ComplianceCheckStatus.Stubbed,
                "No custom domain configured for this tenant — check not applicable.");
        }

        tenant.RecordComplianceCheck(
            ComplianceCheckType.CorporateTaxRegistry,
            ComplianceCheckStatus.Stubbed,
            "External registry integration not yet available — treated as non-blocking.");

        tenant.RecordComplianceCheck(
            ComplianceCheckType.TradeLicenseRegistry,
            ComplianceCheckStatus.Stubbed,
            "External registry integration not yet available — treated as non-blocking.");

        try
        {
            await tenantRepository.UpdateAsync(tenant, ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Rule R.3 fix: a concurrency exception here does NOT necessarily mean
            // the row was deleted — it just as commonly means a duplicate/stale
            // redelivery of this same event raced against another update (e.g. the
            // tenant was approved) between our load and our save. Reload and branch
            // on the actual current state rather than assuming deletion.
            var reloaded = await tenantRepository.FindByIdAsync(message.TenantId, ct);

            if (reloaded is null)
            {
                logger.LogWarning(
                    "TenantSubmittedForApprovalConsumer: tenant {TenantId} confirmed " +
                    "deleted between load and save — skipping.",
                    message.TenantId.Value);
                return;
            }

            if (reloaded.ProvisioningStatus != ProvisioningStatus.PendingApproval)
            {
                logger.LogInformation(
                    "TenantSubmittedForApprovalConsumer: tenant {Slug} advanced to {Status} " +
                    "concurrently with this delivery — the other update already recorded " +
                    "what was needed. Treating this as a harmless stale duplicate.",
                    reloaded.Slug.Value, reloaded.ProvisioningStatus);
                return;
            }

            // Still PendingApproval after a concurrency conflict is NOT expected —
            // this means our compliance checks were lost to a conflicting write that
            // did NOT move the tenant past PendingApproval (e.g. a genuine duplicate
            // of this exact message racing itself). Log loudly; do not silently drop.
            logger.LogWarning(
                "TenantSubmittedForApprovalConsumer: tenant {Slug} is still PendingApproval " +
                "after a concurrency conflict — compliance checks from this delivery were " +
                "lost to a race that did not advance status. This message will be retried " +
                "by MassTransit's redelivery policy.",
                reloaded.Slug.Value);
            throw;
        }

        logger.LogInformation(
            "TenantSubmittedForApprovalConsumer: recorded {Count} compliance checks for tenant {Slug}.",
            tenant.ComplianceChecks.Count, tenant.Slug.Value);
    }

    private static async Task<bool> CheckDnsAsync(string domain, CancellationToken ct)
    {
        try
        {
            var addresses = await Dns.GetHostAddressesAsync(domain, ct);
            return addresses.Length > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }
}