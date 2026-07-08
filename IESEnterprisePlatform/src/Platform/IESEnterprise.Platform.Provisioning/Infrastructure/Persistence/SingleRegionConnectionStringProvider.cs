using IESEnterprise.Platform.Provisioning.Domain.Ports;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using Microsoft.Extensions.Configuration;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence;

/// <summary>
/// Session 4 stub. Ignores <paramref name="hostingRegion"/> entirely and always
/// returns the single existing "Platform" connection string
/// (Server=THUNDER-BIRD\SQLML;...). HostingRegion is captured on the Tenant
/// aggregate for future use but does not yet drive any routing decision.
///
/// Replace this implementation — not its interface — when real multi-region
/// SQL MI routing is built. Callers depend only on IRegionalConnectionStringProvider.
/// </summary>
public sealed class SingleRegionConnectionStringProvider(IConfiguration configuration)
    : IRegionalConnectionStringProvider
{
    public string GetConnectionString(HostingRegion? hostingRegion)
    {
        return configuration.GetConnectionString("Platform")
            ?? throw new InvalidOperationException(
                "Platform connection string is not configured.");
    }
}