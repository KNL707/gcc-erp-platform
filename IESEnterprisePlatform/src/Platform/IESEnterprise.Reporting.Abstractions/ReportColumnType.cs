namespace IESEnterprise.Reporting.Abstractions;

/// <summary>
/// Semantic type of a report column. Drives formatting in exporters and the viewer.
/// </summary>
public enum ReportColumnType
{
    String = 0,
    Integer = 1,
    Decimal = 2,
    Currency = 3,
    Percentage = 4,
    Date = 5,
    DateTime = 6,
    Boolean = 7,
    Guid = 8
}
