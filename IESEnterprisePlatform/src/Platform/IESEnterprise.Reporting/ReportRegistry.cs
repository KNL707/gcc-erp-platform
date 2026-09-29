using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting;

/// <summary>
/// In-memory catalog built once at startup by scanning registered
/// <see cref="IReportDefinition"/> instances.
/// </summary>
public sealed class ReportRegistry : IReportRegistry
{
    private readonly IReadOnlyDictionary<string, IReportDefinition> _byKey;

    public ReportRegistry(IEnumerable<IReportDefinition> definitions)
    {
        _byKey = definitions.ToDictionary(d => d.Key, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<IReportDefinition> All => _byKey.Values.ToList();

    public IReportDefinition? Find(string key) =>
        _byKey.TryGetValue(key, out var d) ? d : null;
}
