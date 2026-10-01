using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Sales;

/// <summary>
/// Price book catalog lines with product display names.
/// </summary>
public sealed class SalesPriceBookEntriesHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "sales.price-book-entries";

    private const int MaxPageSize = 10_000;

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
        var filters = request.Filters ?? new Dictionary<string, string>();

        var where = new List<string> { "pb.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"(pb.BusinessUnitId IS NULL OR pb.BusinessUnitId IN ({string.Join(",", buParams)}))");

        if (filters.TryGetValue("ActiveOnly", out var active)
            && !string.IsNullOrWhiteSpace(active)
            && active.Equals("Yes", StringComparison.OrdinalIgnoreCase))
        {
            where.Add("pb.IsActive = 1");
        }

        if (filters.TryGetValue("PriceBookName", out var name)
            && !string.IsNullOrWhiteSpace(name))
        {
            where.Add("pb.Name LIKE @Name");
            parameters.Add(new SqlParameter("@Name", $"%{name.Trim()}%"));
        }

        var whereSql = string.Join(" AND ", where);

        var pageSql = $"""
            SELECT pb.Name AS PriceBookName,
                   pb.Version,
                   CASE WHEN pb.IsActive = 1 THEN N'Yes' ELSE N'No' END AS BookActive,
                   pb.EffectiveFrom,
                   pb.EffectiveTo,
                   COALESCE(NULLIF(LTRIM(RTRIM(p.Name)), N''), p.ProductCode, N'(product)') AS ProductName,
                   e.UnitPrice,
                   e.CurrencyCode,
                   CASE WHEN pb.BusinessUnitId IS NULL THEN N'Tenant-wide' ELSE N'BU-scoped' END AS Scope
            FROM sales.PriceBooks pb
            INNER JOIN sales.PriceBookEntries e ON e.PriceBookId = pb.Id
            LEFT JOIN sales.Products p ON p.Id = e.ProductId
            WHERE {whereSql}
            ORDER BY pb.Name, ProductName
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*),
                   COUNT(DISTINCT pb.Id),
                   COUNT(DISTINCT e.ProductId),
                   COALESCE(AVG(e.UnitPrice), 0)
            FROM sales.PriceBooks pb
            INNER JOIN sales.PriceBookEntries e ON e.PriceBookId = pb.Id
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

        int total, books, products;
        decimal avgPrice;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            books = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
            products = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
            avgPrice = r.IsDBNull(3) ? 0m : Convert.ToDecimal(r.GetValue(3));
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
                    ["PriceBookName"] = r.IsDBNull(0) ? "" : r.GetString(0),
                    ["Version"] = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1)),
                    ["BookActive"] = r.IsDBNull(2) ? "No" : r.GetString(2),
                    ["EffectiveFrom"] = r.IsDBNull(3) ? null : r.GetValue(3),
                    ["EffectiveTo"] = r.IsDBNull(4) ? null : r.GetValue(4),
                    ["ProductName"] = r.IsDBNull(5) ? "" : r.GetString(5),
                    ["UnitPrice"] = r.IsDBNull(6) ? null : Convert.ToDecimal(r.GetValue(6)),
                    ["CurrencyCode"] = r.IsDBNull(7) ? "" : r.GetString(7),
                    ["Scope"] = r.IsDBNull(8) ? "" : r.GetString(8),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["Entries"] = total,
                ["PriceBooks"] = books,
                ["Products"] = products,
                ["AvgUnitPrice"] = Math.Round(avgPrice, 2),
            },
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    private static SqlParameter[] Clone(List<SqlParameter> src) =>
        src.Select(p => new SqlParameter(p.ParameterName, p.Value)).ToArray();

    private static ReportResult Empty() =>
        new([], 0, new Dictionary<string, decimal>
        {
            ["Entries"] = 0m,
            ["PriceBooks"] = 0m,
            ["Products"] = 0m,
            ["AvgUnitPrice"] = 0m,
        }, DateTimeOffset.UtcNow);
}
