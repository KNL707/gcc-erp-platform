using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

namespace IESEnterprise.Platform.Provisioning.Domain.Ports;

/// <summary>
/// Resolves the SQL Server connection string a Tenant's dedicated database
/// should use, based on its HostingRegion.
///
/// Phase 1 (Session 4) scope: single-region stub only. The registered
/// implementation always returns the existing THUNDER-BIRD\SQLML connection
/// regardless of the region passed in. True multi-region routing (a distinct
/// SQL MI instance per Azure region) is explicitly out of scope for the
/// current 8-session plan — see "Session 4 — Data Residency & Regional
/// Provisioning (Scoped Down)" in the master enhancement plan.
/// </summary>
public interface IRegionalConnectionStringProvider
{
    /// <summary>
    /// Returns the connection string to use for provisioning/accessing a Tenant's
    /// dedicated database. <paramref name="hostingRegion"/> is accepted now so the
    /// call site doesn't need to change when real regional routing is implemented later.
    /// </summary>
    string GetConnectionString(HostingRegion? hostingRegion);
}