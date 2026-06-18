using IESEnterprise.CustomerRelationship.Application.Commands;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Import;

// New file. Add CsvHelper and ClosedXML package references to
// IESEnterprise.CustomerRelationship.csproj before building:
//   <PackageReference Include="CsvHelper" Version="33.1.0" />
//   <PackageReference Include="ClosedXML" Version="0.104.2" />
// Neither library touches EF Core/SqlServer/MassTransit/AspNetCore, so this
// stays clear of the Application/Domain architecture tests (rule set in
// Section 14 of the handoff doc) — it's a pure Infrastructure concern.

public sealed record AccountImportParseResult(
    IReadOnlyList<AccountImportRow> Rows,
    IReadOnlyList<string> FileLevelErrors);

public interface IAccountImportFileParser
{
    Task<AccountImportParseResult> ParseAsync(Stream fileStream, string fileName, CancellationToken ct);
}

public sealed class AccountImportFileParser : IAccountImportFileParser
{
    private const int MaxRows = 10_000;
    private static readonly string[] RequiredColumns = ["Name", "AccountType"];

    public Task<AccountImportParseResult> ParseAsync(Stream fileStream, string fileName, CancellationToken ct)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return Task.FromResult(ext switch
        {
            ".csv" => ParseCsv(fileStream),
            ".xlsx" => ParseXlsx(fileStream),
            _ => new AccountImportParseResult(
                           [], [$"Unsupported file type '{ext}'. Upload a .csv or .xlsx file."])
        });
    }

    private static AccountImportParseResult ParseCsv(Stream fileStream)
    {
        using var reader = new StreamReader(fileStream);
        using var csv = new CsvHelper.CsvReader(reader, System.Globalization.CultureInfo.InvariantCulture);

        if (!csv.Read() || !csv.ReadHeader())
            return new AccountImportParseResult([], ["File is empty or missing a header row."]);

        var missing = RequiredColumns
            .Where(c => csv.HeaderRecord!.All(h => !h.Equals(c, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (missing.Count > 0)
            return new AccountImportParseResult([], [$"Missing required column(s): {string.Join(", ", missing)}"]);

        var rows = new List<AccountImportRow>();
        int rowNumber = 1; // header = row 1, first data row = 2 — matches the row number a user sees in Excel
        while (csv.Read())
        {
            rowNumber++;
            if (rows.Count >= MaxRows)
                return new AccountImportParseResult(
                    rows, [$"File exceeds the {MaxRows:N0} row limit. Split into smaller files."]);

            rows.Add(new AccountImportRow(
                rowNumber,
                Get(csv, "Name"),
                Get(csv, "AccountType"),
                GetOrNull(csv, "Industry"),
                GetOrNull(csv, "Email"),
                GetOrNull(csv, "Phone"),
                GetOrNull(csv, "Website"),
                GetOrNull(csv, "BillingCity"),
                GetOrNull(csv, "BillingCountry")));
        }
        return new AccountImportParseResult(rows, []);
    }

    private static AccountImportParseResult ParseXlsx(Stream fileStream)
    {
        using var wb = new ClosedXML.Excel.XLWorkbook(fileStream);
        var ws = wb.Worksheets.First();
        var headers = ws.Row(1).Cells().Select(c => c.GetString().Trim()).ToList();

        var missing = RequiredColumns
            .Where(c => headers.All(h => !h.Equals(c, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (missing.Count > 0)
            return new AccountImportParseResult([], [$"Missing required column(s): {string.Join(", ", missing)}"]);

        int Col(string name) => headers.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase)) + 1;

        var rows = new List<AccountImportRow>();
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
        for (int r = 2; r <= lastRow; r++)
        {
            if (rows.Count >= MaxRows)
                return new AccountImportParseResult(
                    rows, [$"File exceeds the {MaxRows:N0} row limit. Split into smaller files."]);

            var row = ws.Row(r);
            if (row.IsEmpty()) continue;

            rows.Add(new AccountImportRow(
                r,
                row.Cell(Col("Name")).GetString().Trim(),
                row.Cell(Col("AccountType")).GetString().Trim(),
                NullIfEmpty(row.Cell(Col("Industry")).GetString()),
                NullIfEmpty(row.Cell(Col("Email")).GetString()),
                NullIfEmpty(row.Cell(Col("Phone")).GetString()),
                NullIfEmpty(row.Cell(Col("Website")).GetString()),
                NullIfEmpty(row.Cell(Col("BillingCity")).GetString()),
                NullIfEmpty(row.Cell(Col("BillingCountry")).GetString())));
        }
        return new AccountImportParseResult(rows, []);
    }

    private static string Get(CsvHelper.CsvReader csv, string field) => csv.GetField(field)?.Trim() ?? string.Empty;
    private static string? GetOrNull(CsvHelper.CsvReader csv, string field) => NullIfEmpty(csv.GetField(field));
    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}