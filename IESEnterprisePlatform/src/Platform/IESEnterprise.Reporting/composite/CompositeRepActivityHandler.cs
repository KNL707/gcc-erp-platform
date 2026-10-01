using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Composite;

/// <summary>
/// Activity counts by assignee. BU-scoped. No cross-context joins.
/// </summary>
public sealed class CompositeRepActivityHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "composite.rep-activity";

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

        var where = new List<string> { "a.TenantId = @TenantId", "a.IsDeleted = 0" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"a.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (TryDate(request.Filters, "FromDate", out var from))
        {
            where.Add("a.CreatedAt >= @From");
            parameters.Add(new SqlParameter("@From", from));
        }
        if (TryDate(request.Filters, "ToDate", out var to))
        {
            where.Add("a.CreatedAt < @To");
            parameters.Add(new SqlParameter("@To", to.AddDays(1)));
        }

        var whereSql = string.Join(" AND ", where);

        var pageSql = $"""
            SELECT a.AssignedToUserId,
                   SUM(CASE WHEN a.Type = N'Task' THEN 1 ELSE 0 END) AS Tasks,
                   SUM(CASE WHEN a.Type = N'Call' THEN 1 ELSE 0 END) AS Calls,
                   SUM(CASE WHEN a.Type = N'Meeting' THEN 1 ELSE 0 END) AS Meetings,
                   SUM(CASE WHEN a.Type = N'Note' THEN 1 ELSE 0 END) AS Notes,
                   SUM(CASE WHEN a.Type = N'WhatsAppMessage' THEN 1 ELSE 0 END) AS WhatsApp,
                   SUM(CASE WHEN a.Type = N'Task' AND a.Status = N'Open' THEN 1 ELSE 0 END) AS OpenTasks,
                   SUM(CASE WHEN a.Status = N'Completed' THEN 1 ELSE 0 END) AS Completed,
                   COUNT(*) AS Total
            FROM activitylog.Activities a
            WHERE {whereSql}
            GROUP BY a.AssignedToUserId
            ORDER BY Total DESC
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(DISTINCT a.AssignedToUserId),
                   COUNT(*),
                   SUM(CASE WHEN a.Type = N'Task' AND a.Status = N'Open' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN a.Status = N'Completed' THEN 1 ELSE 0 END)
            FROM activitylog.Activities a
            WHERE {whereSql};
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "activitylog");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(cancellationToken);

        await using (var ctx = new SqlCommand(
            "EXEC sp_set_session_context @key = N'TenantId', @value = @v, @read_only = 1;", conn))
        {
            ctx.Parameters.Add(new SqlParameter("@v", tenantId));
            await ctx.ExecuteNonQueryAsync(cancellationToken);
        }

        int reps, activities, openTasks, completed;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            reps = r.IsDBNull(0) ? 0 : Convert.ToInt32(r.GetValue(0));
            activities = r.GetInt32(1);
            openTasks = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
            completed = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3));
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
                    ["AssignedToUserId"] = r.IsDBNull(0) ? null : r.GetGuid(0),
                    ["Tasks"] = Convert.ToInt32(r.GetValue(1)),
                    ["Calls"] = Convert.ToInt32(r.GetValue(2)),
                    ["Meetings"] = Convert.ToInt32(r.GetValue(3)),
                    ["Notes"] = Convert.ToInt32(r.GetValue(4)),
                    ["WhatsApp"] = Convert.ToInt32(r.GetValue(5)),
                    ["OpenTasks"] = Convert.ToInt32(r.GetValue(6)),
                    ["Completed"] = Convert.ToInt32(r.GetValue(7)),
                    ["Total"] = Convert.ToInt32(r.GetValue(8)),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: reps,
            Totals: new Dictionary<string, decimal>
            {
                ["Reps"] = reps,
                ["Activities"] = activities,
                ["OpenTasks"] = openTasks,
                ["Completed"] = completed,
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
            ["Reps"] = 0m,
            ["Activities"] = 0m,
            ["OpenTasks"] = 0m,
            ["Completed"] = 0m,
        }, DateTimeOffset.UtcNow);
}
