using IESEnterprise.Reporting.Abstractions;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace IESEnterprise.Reporting.Infrastructure;

/// <summary>
/// Landscape PDF with title, generated-at, and a simple table.
/// QuestPDF Community licence is assumed for v1; confirm commercial tier if needed.
/// </summary>
public sealed class PdfReportExporter : IReportExporter
{
    public string Format => "pdf";
    public string ContentType => "application/pdf";

    static PdfReportExporter()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public Task<byte[]> ExportAsync(
        IReportDefinition definition,
        ReportResult result,
        CancellationToken cancellationToken)
    {
        var exportable = definition.Columns.Where(c => c.Exportable).ToList();

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(20);
                page.DefaultTextStyle(x => x.FontSize(9));

                page.Header().Column(col =>
                {
                    col.Item().Text(definition.Title).SemiBold().FontSize(14);
                    col.Item().Text($"Generated: {result.GeneratedAt:yyyy-MM-dd HH:mm} UTC").FontSize(8).FontColor(Colors.Grey.Medium);
                });

                page.Content().PaddingVertical(8).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        foreach (var _ in exportable)
                            cols.RelativeColumn();
                    });

                    table.Header(header =>
                    {
                        foreach (var c in exportable)
                            header.Cell().Background(Colors.Grey.Lighten3).Padding(3).Text(c.Header).SemiBold();
                    });

                    foreach (var row in result.Rows)
                    {
                        foreach (var c in exportable)
                        {
                            row.TryGetValue(c.Field, out var val);
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2)
                                .Padding(3).Text(val?.ToString() ?? string.Empty);
                        }
                    }
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span("Page ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        });

        return Task.FromResult(document.GeneratePdf());
    }
}
