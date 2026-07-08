using System.Net;
using System.Net.Sockets;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.Platform.Provisioning.Application.Queries;

/// <summary>
/// Performs a real DNS resolution check against a candidate custom domain.
/// Used by the OpsPortal "Verify DNS" button on the Create Tenant Infrastructure step.
///
/// This is a pre-flight check only — it does NOT persist anything. The CustomDomain
/// value object is only constructed and saved on the Tenant when CreateTenantCommand
/// actually runs (see CreateTenantCommand.cs, Session 4 addition).
/// </summary>
public sealed record VerifyCustomDomainDnsQuery(string Domain) : IQuery<DnsVerificationResult>;

/// <summary>Result of a DNS resolution attempt against a candidate custom domain.</summary>
public sealed record DnsVerificationResult(
    bool Resolved,
    IReadOnlyList<string> ResolvedIpAddresses,
    string? ErrorMessage);

internal sealed class VerifyCustomDomainDnsHandler
    : IQueryHandler<VerifyCustomDomainDnsQuery, DnsVerificationResult>
{
    public async Task<DnsVerificationResult> Handle(
        VerifyCustomDomainDnsQuery query,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query.Domain))
            return new DnsVerificationResult(false, [], "Enter a domain first.");

        try
        {
            // Genuine resolution — no mocked/simulated success. This is the same
            // system-level lookup a browser or curl would perform.
            var addresses = await Dns.GetHostAddressesAsync(query.Domain, cancellationToken);

            if (addresses.Length == 0)
                return new DnsVerificationResult(false, [], "No DNS records found for this domain.");

            return new DnsVerificationResult(
                true,
                addresses.Select(a => a.ToString()).ToList(),
                null);
        }
        catch (SocketException ex)
        {
            // Covers NXDOMAIN / no such host / unreachable resolver — the expected
            // failure path for a domain whose CNAME hasn't been pointed yet.
            return new DnsVerificationResult(false, [], $"DNS resolution failed: {ex.Message}");
        }
        catch (ArgumentException ex)
        {
            return new DnsVerificationResult(
                false, [], $"'{query.Domain}' is not a resolvable hostname: {ex.Message}");
        }
    }
}