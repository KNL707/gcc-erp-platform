using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using MediatR;

namespace IESEnterprise.Reporting.Infrastructure;

public sealed class ReportAuditWriter(
    IMediator mediator,
    ITenantContext tenantContext) : IReportAuditWriter
{
    public async Task WriteAsync(ReportAuditEvent e, CancellationToken cancellationToken)
    {
        var description = e.Action == "Export"
            ? $"Exported report '{e.ReportKey}' as {e.ExportFormat} ({e.RowCount} rows)"
            : $"Ran report '{e.ReportKey}' ({e.RowCount} rows)";

        var slug = tenantContext.CurrentTenantSlug;
        if (string.IsNullOrWhiteSpace(slug))
            slug = e.TenantId.ToString("N"); // last-resort fallback

        await mediator.Send(new RecordAuditEntryCommand(
            TenantId: e.TenantId,
            TenantSlug: slug,
            BusinessUnitId: e.BusinessUnitId,
            SourceContext: "Reporting",
            Action: e.Action == "Export" ? "Report.Export" : "Report.Run",
            ActorUserId: e.UserId,
            ActorDisplayName: e.UserDisplayName ?? string.Empty,
            ActorEmail: e.UserDisplayName ?? string.Empty,
            EntityType: "Report",
            EntityId: e.ReportKey,
            EntityDescription: description,
            DetailsJson: null), cancellationToken);
    }
}