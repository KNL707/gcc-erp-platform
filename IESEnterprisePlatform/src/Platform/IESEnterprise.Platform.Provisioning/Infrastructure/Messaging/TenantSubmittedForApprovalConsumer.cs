using System.Net;
using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.DomainEvents;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Messaging;

/// <summary>
/// Handles TenantSubmittedForApproval — records compliance check evidence for the
/// approver to review on the Approvals screen. Does not itself approve/reject;
/// that remains a human decision taken via TenantApprovedConsumer's trigger or
/// Tenant.Reject() directly from the OpsPortal.
///
/// DNS check is real (System.Net.Dns) and only runs when a CustomDomain has been
/// captured (Session 4+ wizard step) — otherwise it's marked Stubbed/not-applicable.
/// External registry checks (UAE Corporate Tax Registry, Trade License Registry)
/// are explicitly stubbed pending Phase 2 integration — not fabricated as if real.
/// </summary>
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

        // TODO: Phase 2 external integration — UAE Corporate Tax Registry lookup.
        tenant.RecordComplianceCheck(
            ComplianceCheckType.CorporateTaxRegistry,
            ComplianceCheckStatus.Stubbed,
            "External registry integration not yet available — treated as non-blocking.");

        // TODO: Phase 2 external integration — Trade License Registry lookup.
        tenant.RecordComplianceCheck(
            ComplianceCheckType.TradeLicenseRegistry,
            ComplianceCheckStatus.Stubbed,
            "External registry integration not yet available — treated as non-blocking.");

        await tenantRepository.UpdateAsync(tenant, ct);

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
            // Genuine resolution failure (NXDOMAIN, timeout, etc.) — a real negative result,
            // not an error we swallow silently. Caller records it as a Failed check.
            return false;
        }
    }
}