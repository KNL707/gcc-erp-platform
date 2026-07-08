using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Archival;

/// <summary>
/// Port for exporting a suspended Tenant's data ahead of eventual deprovisioning.
/// Session 7 only requires the stub — Session 8 ("Deprovisioning, Data Export,
/// Audit Context") builds the real implementation: a ZIP of CSV exports per
/// bounded context, written to a local file path only (no SAS URL — Decision #2
/// defers Azure Key Vault/Blob indefinitely).
/// </summary>
public interface IArchiveExportService
{
    /// <summary>
    /// Returns an identifier/path for the export. Session 7 stub returns a
    /// clearly-labeled placeholder — Session 8's real implementation returns
    /// the actual local file path to the ZIP of CSV exports.
    /// </summary>
    Task<string> ExportAsync(TenantId tenantId, string tenantSlug, CancellationToken cancellationToken = default);
}

/// <summary>
/// Session 7 stub. Logs intent only — no file is written, no data is touched.
/// Registered as the only implementation until Session 8 replaces it.
/// </summary>
public sealed class NullArchiveExportService(ILogger<NullArchiveExportService> logger)
    : IArchiveExportService
{
    public Task<string> ExportAsync(
        TenantId tenantId, string tenantSlug, CancellationToken cancellationToken = default)
    {
        logger.LogWarning(
            "Archive export requested for tenant '{Slug}' ({TenantId}) after its 30-day " +
            "suspension grace period elapsed, but IArchiveExportService is stubbed " +
            "(Session 8 builds the real CSV/ZIP export — Decision #2 defers Key Vault/Blob " +
            "indefinitely). No export was actually performed.",
            tenantSlug, tenantId.Value);

        return Task.FromResult("(stub — no export performed, Session 8 pending)");
    }
}