namespace IESEnterprise.Reporting.Abstractions;

/// <summary>
/// Describes a filter that the ReportViewer will render and that handlers will receive
/// inside <see cref="ReportRequest.Filters"/>.
/// </summary>
/// <param name="Key">Key used in the Filters dictionary.</param>
/// <param name="Label">UI label.</param>
/// <param name="Type">Controls rendering and parsing.</param>
/// <param name="Options">Static options for Select / MultiSelect; null otherwise.</param>
/// <param name="Required">When true the viewer blocks run until a value is supplied.</param>
public sealed record ReportFilter(
    string Key,
    string Label,
    ReportFilterType Type,
    IReadOnlyList<string>? Options = null,
    bool Required = false);
