namespace IESEnterprise.Reporting.Abstractions;

/// <summary>
/// Produces a downloadable file for a report result.
/// Implementations live in Reporting.Infrastructure (RPT-B).
/// </summary>
public interface IReportExporter
{
    /// <summary>Format identifier: "xlsx", "csv", or "pdf".</summary>
    string Format { get; }

    /// <summary>MIME type returned to the browser.</summary>
    string ContentType { get; }

    Task<byte[]> ExportAsync(
        IReportDefinition definition,
        ReportResult result,
        CancellationToken cancellationToken);
}
