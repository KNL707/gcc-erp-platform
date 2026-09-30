using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Ops;

/// <summary>
/// Tenant audit trail. Includes rows whose BusinessUnitId is null (tenant-level)
/// or in the caller's effective BU set (rule 5.51).
/// </summary>
public sealed class OpsAuditActivityHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "ops.audit-activity";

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

        var where = new List<string> { "a.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        // Tenant-level events (null BU) + events in allowed BUs
        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"(a.BusinessUnitId IS NULL OR a.BusinessUnitId IN ({string.Join(",", buParams)}))");

        if (request.Filters.TryGetValue("SourceContext", out var ctx) && !string.IsNullOrWhiteSpace(ctx))
        {
            where.Add("a.SourceContext LIKE @SourceContext");
            parameters.Add(new SqlParameter("@SourceContext", $"%{ctx.Trim()}%"));
        }

        if (request.Filters.TryGetValue("Action", out var action) && !string.IsNullOrWhiteSpace(action))
        {
            where.Add("a.Action LIKE @Action");
            parameters.Add(new SqlParameter("@Action", $"%{action.Trim()}%"));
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

        var pageSql = $"""
            SELECT a.OccurredAt,
                   a.SourceContext,
                   a.Action,
                   a.ActorDisplayName,
                   a.ActorEmail,
                   a.EntityType,
                   a.EntityDescription,
                   a.BusinessUnitId
            FROM audit.AuditEntries a
            WHERE {whereSql}
            ORDER BY a.OccurredAt DESC
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*),
                   COUNT(DISTINCT a.SourceContext),
                   COUNT(DISTINCT a.ActorUserId)
            FROM audit.AuditEntries a
            WHERE {whereSql};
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

        int total, contexts, actors;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            contexts = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
            actors = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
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
                    ["SourceContext"] = r.IsDBNull(1) ? "" : r.GetString(1),
                    ["Action"] = r.IsDBNull(2) ? "" : r.GetString(2),
                    ["ActorDisplayName"] = r.IsDBNull(3) ? "" : r.GetString(3),
                    ["ActorEmail"] = r.IsDBNull(4) ? "" : r.GetString(4),
                    ["EntityType"] = r.IsDBNull(5) ? "" : r.GetString(5),
                    ["EntityDescription"] = r.IsDBNull(6) ? "" : r.GetString(6),
                    ["BusinessUnitId"] = r.IsDBNull(7) ? null : r.GetGuid(7),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["Entries"] = total,
                ["Contexts"] = contexts,
                ["Actors"] = actors,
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
            ["Contexts"] = 0m,
            ["Actors"] = 0m,
        }, DateTimeOffset.UtcNow);
}
