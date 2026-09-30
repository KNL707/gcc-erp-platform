using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Sales;

/// <summary>
/// Quote register — totals exclude bundle child lines (ParentQuoteLineId IS NULL),
/// matching Quote.TotalAmount domain rule. CustomerTotal applies header discount/markup.
/// Scoped to effectiveBusinessUnitIds only (rule 5.51).
/// </summary>
public sealed class SalesQuoteRegisterHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "sales.quote-register";

    private const int MaxPageSize = 10_000;

    private static readonly string[] AllowedStatuses =
        ["Draft", "Issued", "Accepted", "Rejected", "Expired"];

    private static readonly Dictionary<string, string> SortMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["QuoteNumber"] = "q.QuoteNumber",
        ["Status"] = "q.Status",
        ["ValidUntil"] = "q.ValidUntil",
        ["TotalAmount"] = "TotalAmount",
        ["CustomerTotal"] = "CustomerTotal",
    };

    public async Task<ReportResult> RunAsync(
        ReportRequest request,
        IReadOnlyList<Guid> effectiveBusinessUnitIds,
        CancellationToken cancellationToken)
    {
        if (effectiveBusinessUnitIds.Count == 0)
            return Empty();

        var tenantId = tenant.CurrentTenantId.Value;
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var page = Math.Max(request.Page, 1);

        var where = new List<string> { "q.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"q.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (request.Filters.TryGetValue("Status", out var status) && !string.IsNullOrWhiteSpace(status))
        {
            if (!AllowedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Invalid Status filter '{status}'.");
            where.Add("q.Status = @Status");
            parameters.Add(new SqlParameter("@Status", status));
        }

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
        var orderBy = request.SortBy is not null && SortMap.TryGetValue(request.SortBy, out var col)
            ? $"{col} {(request.Desc ? "DESC" : "ASC")}, q.Id"
            : "q.ValidUntil DESC, q.QuoteNumber";

        // CustomerTotal = TotalAmount * (1 - discount/100) * (1 + markup/100)
        var pageSql = $"""
            SELECT q.Id,
                   q.QuoteNumber,
                   q.Status,
                   COALESCE(t.TotalAmount, 0) AS TotalAmount,
                   COALESCE(t.TotalAmount, 0)
                     * (1.0 - COALESCE(q.AdditionalDiscountPercent, 0) / 100.0)
                     * (1.0 + COALESCE(q.MarkupPercent, 0) / 100.0) AS CustomerTotal,
                   COALESCE(q.AdditionalDiscountPercent, 0) AS DiscountPct,
                   q.ValidUntil,
                   q.OpportunityId,
                   q.AccountId,
                   q.SalesRepUserId
            FROM sales.Quotes q
            LEFT JOIN (
                SELECT l.QuoteId,
                       SUM(l.Quantity * l.UnitPrice) AS TotalAmount
                FROM sales.QuoteLines l
                WHERE l.ParentQuoteLineId IS NULL
                GROUP BY l.QuoteId
            ) t ON t.QuoteId = q.Id
            WHERE {whereSql}
            ORDER BY {orderBy}
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*),
                   COALESCE(SUM(COALESCE(t.TotalAmount, 0)), 0),
                   COALESCE(SUM(
                     COALESCE(t.TotalAmount, 0)
                     * (1.0 - COALESCE(q.AdditionalDiscountPercent, 0) / 100.0)
                     * (1.0 + COALESCE(q.MarkupPercent, 0) / 100.0)
                   ), 0),
                   SUM(CASE WHEN q.Status = N'Accepted' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN q.Status = N'Issued' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN q.Status = N'Draft' THEN 1 ELSE 0 END)
            FROM sales.Quotes q
            LEFT JOIN (
                SELECT l.QuoteId,
                       SUM(l.Quantity * l.UnitPrice) AS TotalAmount
                FROM sales.QuoteLines l
                WHERE l.ParentQuoteLineId IS NULL
                GROUP BY l.QuoteId
            ) t ON t.QuoteId = q.Id
            WHERE {whereSql};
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

        int total, accepted, issued, draft;
        decimal lineTotal, customerTotal;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            lineTotal = r.IsDBNull(1) ? 0m : Convert.ToDecimal(r.GetValue(1));
            customerTotal = r.IsDBNull(2) ? 0m : Convert.ToDecimal(r.GetValue(2));
            accepted = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3));
            issued = r.IsDBNull(4) ? 0 : Convert.ToInt32(r.GetValue(4));
            draft = r.IsDBNull(5) ? 0 : Convert.ToInt32(r.GetValue(5));
        }

        var rows = new List<IReadOnlyDictionary<string, object?>>();
        await using (var cmd = new SqlCommand(pageSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            cmd.Parameters.Add(new SqlParameter("@Skip", (page - 1) * pageSize));
            cmd.Parameters.Add(new SqlParameter("@Take", pageSize));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await r.ReadAsync(cancellationToken))
            {
                rows.Add(new Dictionary<string, object?>
                {
                    ["QuoteId"] = r.GetGuid(0),
                    ["QuoteNumber"] = r.IsDBNull(1) ? "" : r.GetString(1),
                    ["Status"] = r.IsDBNull(2) ? "" : r.GetString(2),
                    ["TotalAmount"] = r.IsDBNull(3) ? 0m : Convert.ToDecimal(r.GetValue(3)),
                    ["CustomerTotal"] = r.IsDBNull(4) ? 0m : Convert.ToDecimal(r.GetValue(4)),
                    ["DiscountPct"] = r.IsDBNull(5) ? 0m : Convert.ToDecimal(r.GetValue(5)),
                    ["ValidUntil"] = r.IsDBNull(6) ? null : r.GetValue(6),
                    ["OpportunityId"] = r.IsDBNull(7) ? null : r.GetGuid(7),
                    ["AccountId"] = r.IsDBNull(8) ? null : r.GetGuid(8),
                    ["SalesRepUserId"] = r.IsDBNull(9) ? null : r.GetGuid(9),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["Quotes"] = total,
                ["PipelineValue"] = lineTotal,
                ["CustomerTotal"] = customerTotal,
                ["Accepted"] = accepted,
                ["Issued"] = issued,
                ["Draft"] = draft,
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
            ["PipelineValue"] = 0m,
            ["CustomerTotal"] = 0m,
            ["Accepted"] = 0m,
            ["Issued"] = 0m,
            ["Draft"] = 0m,
        }, DateTimeOffset.UtcNow);
}
