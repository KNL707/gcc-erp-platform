namespace IESEnterprise.Reporting.Abstractions;

/// <summary>
/// Writes a single audit record for a report run or export.
/// Implementation (RPT-B) maps onto the existing RecordAuditEntryCommand.
/// </summary>
public interface IReportAuditWriter
{
    Task WriteAsync(ReportAuditEvent auditEvent, CancellationToken cancellationToken);
}
