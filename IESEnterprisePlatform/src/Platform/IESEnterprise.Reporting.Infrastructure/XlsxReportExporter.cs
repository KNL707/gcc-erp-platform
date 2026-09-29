using ClosedXML.Excel;
using IESEnterprise.Reporting.Abstractions;

namespace IESEnterprise.Reporting.Infrastructure;

public sealed class XlsxReportExporter : IReportExporter
{
    public string Format => "xlsx";
    public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public Task<byte[]> ExportAsync(
        IReportDefinition definition,
        ReportResult result,
        CancellationToken cancellationToken)
    {
        var exportable = definition.Columns.Where(c => c.Exportable).ToList();

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Report");

        // Header
        for (var i = 0; i < exportable.Count; i++)
        {
            var cell = sheet.Cell(1, i + 1);
            cell.Value = exportable[i].Header;
            cell.Style.Font.Bold = true;
        }

        // Data
        var rowIdx = 2;
        foreach (var row in result.Rows)
        {
            for (var i = 0; i < exportable.Count; i++)
            {
                var col = exportable[i];
                row.TryGetValue(col.Field, out var value);
                var cell = sheet.Cell(rowIdx, i + 1);
                SetCellValue(cell, value, col);
            }
            rowIdx++;
        }

        // Totals row
        if (result.Totals is { Count: > 0 })
        {
            sheet.Cell(rowIdx, 1).Value = "Totals";
            sheet.Cell(rowIdx, 1).Style.Font.Bold = true;
            for (var i = 0; i < exportable.Count; i++)
            {
                if (result.Totals.TryGetValue(exportable[i].Field, out var total))
                {
                    sheet.Cell(rowIdx, i + 1).Value = total;
                    sheet.Cell(rowIdx, i + 1).Style.Font.Bold = true;
                }
            }
        }

        sheet.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return Task.FromResult(ms.ToArray());
    }

    private static void SetCellValue(IXLCell cell, object? value, ReportColumn col)
    {
        if (value is null)
        {
            cell.Value = Blank.Value;
            return;
        }

        switch (value)
        {
            case string s: cell.Value = s; break;
            case int i: cell.Value = i; break;
            case long l: cell.Value = l; break;
            case decimal d: cell.Value = d; break;
            case double dbl: cell.Value = dbl; break;
            case bool b: cell.Value = b; break;
            case DateTimeOffset dto: cell.Value = dto.DateTime; break;
            case DateTime dt: cell.Value = dt; break;
            case Guid g: cell.Value = g.ToString(); break;
            default: cell.Value = value.ToString(); break;
        }

        if (!string.IsNullOrEmpty(col.Format) &&
            (col.Type is ReportColumnType.Currency or ReportColumnType.Decimal or ReportColumnType.Percentage
                or ReportColumnType.Date or ReportColumnType.DateTime))
        {
            cell.Style.NumberFormat.Format = col.Format;
        }
    }
}
