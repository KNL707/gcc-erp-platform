namespace IESEnterprise.Reporting.Abstractions;

/// <summary>
/// Executes a single report. One implementation per report, co-located with its definition
/// inside the owning bounded context.
/// </summary>
/// <remarks>
/// Handlers receive an already-validated list of effective BusinessUnit IDs.
/// They must never read the BU list from the original <see cref="ReportRequest"/>.
/// </remarks>
public interface IReportHandler
{
    /// <summary>Must match the corresponding <see cref="IReportDefinition.Key"/>.</summary>
    string Key { get; }

    Task<ReportResult> RunAsync(
        ReportRequest request,
        IReadOnlyList<Guid> effectiveBusinessUnitIds,
        CancellationToken cancellationToken);
}
