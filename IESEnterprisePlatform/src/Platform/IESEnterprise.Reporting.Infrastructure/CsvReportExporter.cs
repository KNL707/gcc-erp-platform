using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Infrastructure;

public sealed class CsvReportExporter : IReportExporter
{
    public string Format => "csv";
    public string ContentType => "text/csv; charset=utf-8";

    public Task<byte[]> ExportAsync(
        IReportDefinition definition,
        ReportResult result,
        CancellationToken cancellationToken)
    {
        var exportable = definition.Columns.Where(c => c.Exportable).ToList();

        using var ms = new MemoryStream();
        // UTF-8 BOM for Excel compatibility
        ms.Write([0xEF, 0xBB, 0xBF]);

        using var writer = new StreamWriter(ms, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), leaveOpen: true);
        using var csv = new CsvWriter(writer, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true
        });

        foreach (var col in exportable)
            csv.WriteField(col.Header);
        csv.NextRecord();

        foreach (var row in result.Rows)
        {
            foreach (var col in exportable)
            {
                row.TryGetValue(col.Field, out var value);
                csv.WriteField(FormatValue(value, col));
            }
            csv.NextRecord();
        }

        writer.Flush();
        return Task.FromResult(ms.ToArray());
    }

    private static string FormatValue(object? value, ReportColumn col)
    {
        if (value is null) return string.Empty;
        return col.Type switch
        {
            ReportColumnType.Date or ReportColumnType.DateTime
                when value is DateTimeOffset dto => dto.ToString(col.Format ?? "yyyy-MM-dd HH:mm"),
            ReportColumnType.Date or ReportColumnType.DateTime
                when value is DateTime dt => dt.ToString(col.Format ?? "yyyy-MM-dd HH:mm"),
            ReportColumnType.Currency or ReportColumnType.Decimal or ReportColumnType.Percentage
                when value is IFormattable f => f.ToString(col.Format ?? "N2", CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };
    }
}
