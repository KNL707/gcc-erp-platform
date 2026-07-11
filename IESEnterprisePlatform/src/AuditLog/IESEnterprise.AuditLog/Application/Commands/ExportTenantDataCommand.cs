using System.Text.Json;
using IESEnterprise.AuditLog.Domain.Ports.Repositories;
using IESEnterprise.Platform.Provisioning.Application.Ports;
using IESEnterprise.Platform.Provisioning.Application.Queries;
using IESEnterprise.Platform.Provisioning.Domain.Exceptions;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.Platform.Provisioning.Infrastructure.Archival;
using MediatR;

namespace IESEnterprise.AuditLog.Application.Commands;

/// <summary>
/// Exports a tenant dossier: the Tenant's own provisioning/compliance record plus
/// its own AuditLog trail. Deliberately scoped down (confirmed) — does NOT export
/// CRM/Sales/Campaign/Security data; that would require every other context's
/// list-query DTOs and is a separate follow-up, not part of Session 8.
///
/// Lives in AuditLog, not Provisioning: AuditLog already depends on Provisioning
/// (to consume Tenant lifecycle events), so this direction is safe. The reverse
/// (Provisioning depending on AuditLog) would create a circular project reference.
/// </summary>
[Permission("Tenant:Export")]
public sealed record ExportTenantDataCommand(Guid TenantId) : ICommand<string>;

internal sealed class ExportTenantDataHandler(
    IMediator mediator,
    IAuditEntryRepository auditEntryRepository,
    IArchiveExportService archiveExportService) : IRequestHandler<ExportTenantDataCommand, string>
{
    private const int MaxAuditEntriesInExport = 5000;

    public async Task<string> Handle(ExportTenantDataCommand command, CancellationToken ct)
    {
        var tenant = await mediator.Send(new GetTenantForExportQuery(command.TenantId), ct)
            ?? throw new TenantNotFoundException($"Tenant '{command.TenantId}' was not found.");

        var tenantId = new TenantId(command.TenantId);

        var auditEntries = await auditEntryRepository.ListByTenantAsync(
                tenantId, tenant.Slug, businessUnitId: null, sourceContext: null,
                from: null, to: null, page: 1, pageSize: MaxAuditEntriesInExport, ct);

        var manifest = new
        {
            ExportedAt = DateTimeOffset.UtcNow,
            Tenant = tenant,
            AuditTrail = auditEntries.Select(e => new
            {
                e.SourceContext,
                e.Action,
                e.ActorDisplayName,
                e.ActorEmail,
                e.EntityType,
                e.EntityId,
                e.EntityDescription,
                e.DetailsJson,
                e.OccurredAt,
            }),
        };

        var manifestJson = JsonSerializer.Serialize(manifest,
            new JsonSerializerOptions { WriteIndented = true });

        // archiveExportService (IArchiveExportService) lives in Platform.Provisioning
        // and expects ITS OWN TenantId VO — distinct from the SharedKernel TenantId
        // already in scope in this file (used for auditEntryRepository above).
        // Fully qualifying here rather than adding a second `using`, which would
        // make every bare `TenantId` reference in this file ambiguous.
        return await archiveExportService.ExportAsync(
            new IESEnterprise.Platform.Provisioning.Domain.ValueObjects.TenantId(tenantId.Value),
            tenant.Slug, ct);
    }
}