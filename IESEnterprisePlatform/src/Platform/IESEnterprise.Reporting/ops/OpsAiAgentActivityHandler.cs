using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Ops;

/// <summary>
/// AI activity report with plan §1.2 metrics:
/// AiTransactions = COUNT(DISTINCT AiCorrelationId) where ChangeOrigin = AiAgent,
/// AiEntityChanges = AiAgent row count, DownstreamEffects = System+Parent rows (informational).
/// Note: the default WHERE still filters ChangeOrigin = AiAgent for the row list;
/// DownstreamEffects is 0 unless filters are widened later.
/// </summary>
public sealed class OpsAiAgentActivityHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "ops.ai-agent-activity";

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

        var where = new List<string>
        {
            "a.TenantId = @TenantId",
            "a.ChangeOrigin = N'AiAgent'"
        };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"(a.BusinessUnitId IS NULL OR a.BusinessUnitId IN ({string.Join(",", buParams)}))");

        if (request.Filters.TryGetValue("Feature", out var feature) && !string.IsNullOrWhiteSpace(feature))
        {
            where.Add("a.Feature LIKE @Feature");
            parameters.Add(new SqlParameter("@Feature", $"%{feature.Trim()}%"));
        }

        if (request.Filters.TryGetValue("Path", out var path) && !string.IsNullOrWhiteSpace(path))
        {
            where.Add("a.Path = @Path");
            parameters.Add(new SqlParameter("@Path", path.Trim()));
        }

        if (TryDate(request.Filters, "FromDate", out var from))
        {
            where.Add("a.OccurredAt >= @From");
            parameters.Add(new SqlParameter("@From", from));
        }
        if (TryDate(request.Filters, "ToDate", out var to))
        {
            where.Add("a.OccurredAt < @To");
            parameters.Add(new SqlParameter("@To", to.AddDays(1)));
        }

        var whereSql = string.Join(" AND ", where);

        // Headline + component metrics (plan §1.2)
        var metricsSql = $"""
            SELECT
                COUNT(*),
                COUNT(DISTINCT CASE WHEN a.ChangeOrigin = N'AiAgent' AND a.AiCorrelationId IS NOT NULL THEN a.AiCorrelationId END),
                COUNT(CASE WHEN a.ChangeOrigin = N'AiAgent' THEN 1 END),
                COUNT(CASE WHEN a.ChangeOrigin = N'System' AND a.ParentCorrelationId IS NOT NULL THEN 1 END)
            FROM audit.AuditEntries a
            WHERE {whereSql}
            """;

        var pageSql = $"""
            SELECT a.OccurredAt,
                   a.Feature,
                   a.Path,
                   a.Action,
                   a.EntityType,
                   a.EntityDescription,
                   a.ActorDisplayName,
                   a.ChangeOrigin,
                   a.AiCorrelationId,
                   a.BusinessUnitId
            FROM audit.AuditEntries a
            WHERE {whereSql}
            ORDER BY a.OccurredAt DESC
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "audit");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(cancellationToken);

        await using (var ctxCmd = new SqlCommand(
            "EXEC sp_set_session_context @key = N'TenantId', @value = @v, @read_only = 1;", conn))
        {
            ctxCmd.Parameters.Add(new SqlParameter("@v", tenantId));
            await ctxCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        int total = 0, aiTransactions = 0, aiEntityChanges = 0, downstreamEffects = 0;
        await using (var cmd = new SqlCommand(metricsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            if (await r.ReadAsync(cancellationToken))
            {
                total = Convert.ToInt32(r.GetValue(0));
                aiTransactions = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
                aiEntityChanges = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
                downstreamEffects = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3));
            }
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
                    ["OccurredAt"] = r.GetValue(0),
                    ["Feature"] = r.IsDBNull(1) ? "" : r.GetString(1),
                    ["Path"] = r.IsDBNull(2) ? "" : r.GetString(2),
                    ["Action"] = r.IsDBNull(3) ? "" : r.GetString(3),
                    ["EntityType"] = r.IsDBNull(4) ? "" : r.GetString(4),
                    ["EntityDescription"] = r.IsDBNull(5) ? "" : r.GetString(5),
                    ["ActorDisplayName"] = r.IsDBNull(6) ? "" : r.GetString(6),
                    ["ChangeOrigin"] = r.IsDBNull(7) ? "" : r.GetString(7),
                    ["AiCorrelationId"] = r.IsDBNull(8) ? null : r.GetGuid(8),
                    ["BusinessUnitId"] = r.IsDBNull(9) ? null : r.GetGuid(9),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["Entries"] = total,
                ["AiTransactions"] = aiTransactions,
                ["AiEntityChanges"] = aiEntityChanges,
                ["DownstreamEffects"] = downstreamEffects,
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
            ["Entries"] = 0m,
            ["AiTransactions"] = 0m,
            ["AiEntityChanges"] = 0m,
            ["DownstreamEffects"] = 0m,
        }, DateTimeOffset.UtcNow);
}
