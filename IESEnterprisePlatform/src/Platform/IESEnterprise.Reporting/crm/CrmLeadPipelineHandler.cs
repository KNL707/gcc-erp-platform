using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Crm;

public sealed class CrmLeadPipelineHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "crm.lead-pipeline";

    private const int MaxPageSize = 10_000;   // export row cap
    private static readonly string[] AllowedStatuses = ["New", "Working", "Qualified", "Disqualified"];

    // Sort whitelist: request value -> SQL expression. Never concatenate SortBy directly.
    private static readonly Dictionary<string, string> SortMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Name"] = "Name",
        ["Status"] = "l.Status",
        ["CreatedAt"] = "l.CreatedAt",
        ["EstimatedValue"] = "l.EstimatedBudget"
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

        // ── WHERE clause: parameterised only ─────────────────────────────
        var where = new List<string> { "l.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"l.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (request.Filters.TryGetValue("Status", out var status) && !string.IsNullOrWhiteSpace(status))
        {
            if (!AllowedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Invalid Status filter '{status}'.");
            where.Add("l.Status = @Status");
            parameters.Add(new SqlParameter("@Status", status));
        }
        if (TryDate(request.Filters, "FromDate", out var from))
        {
            where.Add("l.CreatedAt >= @From");
            parameters.Add(new SqlParameter("@From", from));
        }
        if (TryDate(request.Filters, "ToDate", out var to))
        {
            where.Add("l.CreatedAt < @To");                // exclusive next-day bound
            parameters.Add(new SqlParameter("@To", to.AddDays(1)));
        }

        var whereSql = string.Join(" AND ", where);
        var orderBy = request.SortBy is not null && SortMap.TryGetValue(request.SortBy, out var col)
            ? $"{col} {(request.Desc ? "DESC" : "ASC")}, l.LeadId"
            : "l.CreatedAt DESC, l.LeadId";

        var pageSql = $"""
            SELECT l.LeadId AS LeadId,
                   COALESCE(NULLIF(LTRIM(RTRIM(CONCAT(l.FirstName, ' ', l.LastName))), ''), l.Description) AS Name,
                   l.Status, l.CreatedAt, l.EstimatedBudget AS EstimatedValue
            FROM crm.Leads l
            WHERE {whereSql}
            ORDER BY {orderBy}
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*), COALESCE(SUM(l.EstimatedBudget), 0)
            FROM crm.Leads l WHERE {whereSql};
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "crm");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(cancellationToken);

        // Raw SqlConnection bypasses PoolTenantConnectionInterceptor, so set the
        // RLS session context ourselves (rule R.1/R.2). The explicit TenantId filter
        // above is the second layer for Isolated tier.
        await using (var ctx = new SqlCommand(
            "EXEC sp_set_session_context @key = N'TenantId', @value = @v, @read_only = 1;", conn))
        {
            ctx.Parameters.Add(new SqlParameter("@v", tenantId));
            await ctx.ExecuteNonQueryAsync(cancellationToken);
        }

        long total; decimal sum;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            sum = r.GetDecimal(1);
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
                    ["LeadId"] = r.GetGuid(0),
                    ["Name"] = r.IsDBNull(1) ? "" : r.GetString(1),
                    ["Status"] = r.IsDBNull(2) ? "" : r.GetString(2),
                    ["CreatedAt"] = r.GetValue(3),
                    ["EstimatedValue"] = r.IsDBNull(4) ? null : r.GetDecimal(4)
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: (int)total,
            Totals: new Dictionary<string, decimal> { ["EstimatedValue"] = sum },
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
        new([], 0, new Dictionary<string, decimal> { ["EstimatedValue"] = 0m }, DateTimeOffset.UtcNow);
}