using IESEnterprise.AuditLog.Application.Commands;
using IESEnterprise.Reporting.Abstractions;
using MediatR;

namespace IESEnterprise.Reporting.Infrastructure;

/// <summary>
/// Maps <see cref="ReportAuditEvent"/> onto the existing <c>RecordAuditEntryCommand</c>.
/// No second audit mechanism is introduced (rule 5.49).
/// </summary>
public sealed class ReportAuditWriter(IMediator mediator) : IReportAuditWriter
{
    public async Task WriteAsync(ReportAuditEvent e, CancellationToken cancellationToken)
    {
        var summary = e.Action == "Export"
            ? $"Exported report '{e.ReportKey}' as {e.ExportFormat} ({e.RowCount} rows)"
            : $"Ran report '{e.ReportKey}' ({e.RowCount} rows)";

        // RecordAuditEntryCommand signature (confirmed from source):
        // TenantId, TenantSlug, BusinessUnitId, ...
        // We pass a minimal payload; TenantSlug is resolved by the handler when possible.
        await mediator.Send(new RecordAuditEntryCommand(
            TenantId: e.TenantId,
            TenantSlug: string.Empty,          // handler may enrich from context
            BusinessUnitId: e.BusinessUnitId,
            ActorUserId: e.UserId,
            ActorDisplayName: e.UserDisplayName ?? string.Empty,
            Action: e.Action == "Export" ? "Report.Export" : "Report.Run",
            EntityType: "Report",
            EntityId: e.ReportKey,
            Summary: summary,
            DetailsJson: null,
            OccurredAt: e.OccurredAt), cancellationToken);
    }
}
