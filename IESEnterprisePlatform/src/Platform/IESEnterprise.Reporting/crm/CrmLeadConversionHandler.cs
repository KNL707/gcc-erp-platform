using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Crm;

public sealed class CrmLeadConversionHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "crm.lead-conversion";

    public async Task<ReportResult> RunAsync(
        ReportRequest request,
        IReadOnlyList<Guid> effectiveBusinessUnitIds,
        CancellationToken cancellationToken)
    {
        if (effectiveBusinessUnitIds.Count == 0)
            return Empty();

        var tenantId = tenant.CurrentTenantId.Value;

        var where = new List<string> { "l.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"l.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (TryDate(request.Filters, "FromDate", out var from))
        {
            where.Add("l.CreatedAt >= @From");
            parameters.Add(new SqlParameter("@From", from));
        }
        if (TryDate(request.Filters, "ToDate", out var to))
        {
            where.Add("l.CreatedAt < @To");
            parameters.Add(new SqlParameter("@To", to.AddDays(1)));
        }

        var whereSql = string.Join(" AND ", where);

        var sql = $"""
            SELECT l.Status,
                   COUNT(*) AS LeadCount,
                   COALESCE(SUM(l.EstimatedBudget), 0) AS EstimatedValue
            FROM crm.Leads l
            WHERE {whereSql}
            GROUP BY l.Status
            ORDER BY LeadCount DESC;
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "crm");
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
                    r.GetDecimal(2)));
            }
        }

        var total = raw.Sum(x => x.Count);
        var converted = raw.Where(x => x.Status.Equals("Converted", StringComparison.OrdinalIgnoreCase))
                           .Sum(x => x.Count);
        var qualified = raw.Where(x => x.Status.Equals("Qualified", StringComparison.OrdinalIgnoreCase))
                           .Sum(x => x.Count);

        var rows = raw.Select(x => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
        {
            ["Status"] = x.Status,
            ["LeadCount"] = x.Count,
            ["EstimatedValue"] = x.Value,
            ["PctOfTotal"] = total == 0 ? 0m : Math.Round(100m * x.Count / total, 1),
        }).ToList();

        return new ReportResult(
            Rows: rows,
            TotalCount: rows.Count,
            Totals: new Dictionary<string, decimal>
            {
                ["TotalLeads"] = total,
                ["Converted"] = converted,
                ["Qualified"] = qualified,
                ["ConversionRate"] = total == 0 ? 0m : Math.Round(100m * converted / total, 1),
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
            ["TotalLeads"] = 0m,
            ["Converted"] = 0m,
            ["Qualified"] = 0m,
            ["ConversionRate"] = 0m,
        }, DateTimeOffset.UtcNow);
}
