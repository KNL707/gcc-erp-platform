namespace IESEnterprise.Reporting.Abstractions;

/// <summary>
/// Controls how a filter is rendered in the ReportViewer and how the value is parsed.
/// </summary>
public enum ReportFilterType
{
    Text = 0,
    Number = 1,
    Date = 2,
    DateRange = 3,
    Boolean = 4,
    Select = 5,          // single-select from Options
    MultiSelect = 6,     // multi-select from Options
    BusinessUnit = 7     // special: resolved against allowed_bus
}
