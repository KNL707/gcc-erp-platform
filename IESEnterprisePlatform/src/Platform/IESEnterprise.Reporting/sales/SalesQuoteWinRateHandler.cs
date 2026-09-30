using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Sales;

/// <summary>
/// Quote outcome distribution + win rate (Accepted / (Accepted+Rejected)).
/// BU-scoped via effectiveBusinessUnitIds.
/// </summary>
public sealed class SalesQuoteWinRateHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "sales.quote-win-rate";

    public async Task<ReportResult> RunAsync(
        ReportRequest request,
        IReadOnlyList<Guid> effectiveBusinessUnitIds,
        CancellationToken cancellationToken)
    {
        if (effectiveBusinessUnitIds.Count == 0)
            return Empty();

        var tenantId = tenant.CurrentTenantId.Value;

        var where = new List<string> { "q.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"q.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (TryDate(request.Filters, "ValidFrom", out var from))
        {
            where.Add("q.ValidUntil >= @ValidFrom");
            parameters.Add(new SqlParameter("@ValidFrom", from));
        }
        if (TryDate(request.Filters, "ValidTo", out var to))
        {
            where.Add("q.ValidUntil <= @ValidTo");
            parameters.Add(new SqlParameter("@ValidTo", to));
        }

        var whereSql = string.Join(" AND ", where);

        var sql = $"""
            SELECT q.Status,
                   COUNT(*) AS QuoteCount,
                   COALESCE(SUM(
                     COALESCE(t.TotalAmount, 0)
                     * (1.0 - COALESCE(q.AdditionalDiscountPercent, 0) / 100.0)
                     * (1.0 + COALESCE(q.MarkupPercent, 0) / 100.0)
                   ), 0) AS CustomerTotal
            FROM sales.Quotes q
            LEFT JOIN (
                SELECT l.QuoteId,
                       SUM(l.Quantity * l.UnitPrice) AS TotalAmount
                FROM sales.QuoteLines l
                WHERE l.ParentQuoteLineId IS NULL
                GROUP BY l.QuoteId
            ) t ON t.QuoteId = q.Id
            WHERE {whereSql}
            GROUP BY q.Status
            ORDER BY QuoteCount DESC;
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "sales");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(cancellationToken);

        await using (var ctx = new SqlCommand(
            "EXEC sp_set_session_context @key = N'TenantId', @value = @v, @read_only = 1;", conn))
        {
            ctx.Parameters.Add(new SqlParameter("@v", tenantId));
            await ctx.ExecuteNonQueryAsync(cancellationToken);
        }

        var raw = new List<(string Status, int Count, decimal Value)>();
        await using (var cmd = new SqlCommand(sql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await r.ReadAsync(cancellationToken))
            {
                raw.Add((
                    r.IsDBNull(0) ? "(unknown)" : r.GetString(0),
                    r.GetInt32(1),
                    Convert.ToDecimal(r.GetValue(2))));
            }
        }

        var total = raw.Sum(x => x.Count);
        var accepted = raw.Where(x => x.Status.Equals("Accepted", StringComparison.OrdinalIgnoreCase)).Sum(x => x.Count);
        var rejected = raw.Where(x => x.Status.Equals("Rejected", StringComparison.OrdinalIgnoreCase)).Sum(x => x.Count);
        var decided = accepted + rejected;

        var rows = raw.Select(x => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
        {
            ["Status"] = x.Status,
            ["QuoteCount"] = x.Count,
            ["CustomerTotal"] = x.Value,
            ["PctOfTotal"] = total == 0 ? 0m : Math.Round(100m * x.Count / total, 1),
        }).ToList();

        return new ReportResult(
            Rows: rows,
            TotalCount: rows.Count,
            Totals: new Dictionary<string, decimal>
            {
                ["Quotes"] = total,
                ["Accepted"] = accepted,
                ["Rejected"] = rejected,
                ["WinRate"] = decided == 0 ? 0m : Math.Round(100m * accepted / decided, 1),
            },
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    private static bool TryDate(IReadOnlyDictionary<string, string> f, string key, out DateTime value)
    {
        value = default;
        return f.TryGetValue(key, out var s) && !string.IsNullOrWhiteSpace(s) &&
               DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                                      DateTimeStyles.None, out value);
    }

    private static SqlParameter[] Clone(List<SqlParameter> src) =>
        src.Select(p => new SqlParameter(p.ParameterName, p.Value)).ToArray();

    private static ReportResult Empty() =>
        new([], 0, new Dictionary<string, decimal>
        {
            ["Quotes"] = 0m,
            ["Accepted"] = 0m,
            ["Rejected"] = 0m,
            ["WinRate"] = 0m,
        }, DateTimeOffset.UtcNow);
}
