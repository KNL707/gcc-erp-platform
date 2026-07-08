using IESEnterprise.Platform.Provisioning.Application.Ports;
using Microsoft.Extensions.Configuration;
using System.IO.Compression;
using IESEnterprise.Platform.Provisioning.Infrastructure.Archival;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Services;

/// <summary>
/// Writes a single-entry ZIP (manifest.json) to a local export directory.
/// Scope (confirmed): tenant-lifecycle dossier only — the Tenant record,
/// its ComplianceChecks, and its own AuditEntries. Does NOT export CRM/Sales/
/// Campaign/Security data — that would require each context's list-query DTOs
/// which are not yet in hand; a genuine follow-up, not an oversight.
/// </summary>
public sealed class LocalFileArchiveExportService(IConfiguration configuration) 
{
    public async Task<string> ExportTenantDossierAsync(
        Guid tenantId, string tenantSlug, string manifestJson, CancellationToken ct = default)
    {
        var exportRoot = configuration["Provisioning:ExportDirectory"]
            ?? Path.Combine(AppContext.BaseDirectory, "tenant-exports");
        Directory.CreateDirectory(exportRoot);

        var fileName = $"{tenantSlug}-{tenantId}-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.zip";
        var fullPath = Path.Combine(exportRoot, fileName);

        using var archive = ZipFile.Open(fullPath, ZipArchiveMode.Create);
        var entry = archive.CreateEntry("manifest.json");
        await using var stream = entry.Open();
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(manifestJson);

        return fullPath;
    }
}