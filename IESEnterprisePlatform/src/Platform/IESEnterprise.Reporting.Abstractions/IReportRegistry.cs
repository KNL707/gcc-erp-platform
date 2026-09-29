namespace IESEnterprise.Reporting.Abstractions;

/// <summary>
/// Catalog of all registered reports. Built by assembly scanning in RPT-C.
/// </summary>
public interface IReportRegistry
{
    IReadOnlyList<IReportDefinition> All { get; }

    IReportDefinition? Find(string key);
}
