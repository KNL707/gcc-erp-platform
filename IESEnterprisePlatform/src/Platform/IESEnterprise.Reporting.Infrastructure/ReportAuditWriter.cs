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
        var description = e.Action == "Export"
            ? $"Exported report '{e.ReportKey}' as {e.ExportFormat} ({e.RowCount} rows)"
            : $"Ran report '{e.ReportKey}' ({e.RowCount} rows)";

        await mediator.Send(new RecordAuditEntryCommand(
            TenantId: e.TenantId,
            TenantSlug: string.Empty,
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
