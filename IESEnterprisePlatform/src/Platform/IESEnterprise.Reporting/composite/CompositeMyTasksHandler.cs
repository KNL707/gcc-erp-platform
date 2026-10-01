using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Composite;

/// <summary>
/// Task activities from activitylog.Activities. BU-scoped.
/// Optional AssignedToUserId filter (pass current user id from client for "my" tasks).
/// </summary>
public sealed class CompositeMyTasksHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "composite.my-tasks";

    private const int MaxPageSize = 10_000;

    private static readonly string[] AllowedStatuses = ["Open", "Completed", "Cancelled"];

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

        // ReportViewer may omit Filters or send null values for empty dropdowns
        var filters = request.Filters ?? new Dictionary<string, string>();

        var where = new List<string>
        {
            "a.TenantId = @TenantId",
            "a.Type = N'Task'",
            "a.IsDeleted = 0"
        };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"a.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (filters.TryGetValue("AssignedToUserId", out var assigneeRaw)
            && !string.IsNullOrWhiteSpace(assigneeRaw)
            && Guid.TryParse(assigneeRaw, out var assigneeId)
            && assigneeId != Guid.Empty)
        {
            where.Add("a.AssignedToUserId = @Assignee");
            parameters.Add(new SqlParameter("@Assignee", assigneeId));
        }

        if (filters.TryGetValue("Status", out var status) && !string.IsNullOrWhiteSpace(status))
        {
            if (!AllowedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Invalid Status '{status}'.");
            where.Add("a.Status = @Status");
            parameters.Add(new SqlParameter("@Status", status));
        }
        else
        {
            // Default: open tasks (classic "my tasks" view)
            where.Add("a.Status = N'Open'");
        }

        if (filters.TryGetValue("OverdueOnly", out var overdue)
            && !string.IsNullOrWhiteSpace(overdue)
            && overdue.Equals("Yes", StringComparison.OrdinalIgnoreCase))
        {
            where.Add("a.DueAt IS NOT NULL AND a.DueAt < SYSUTCDATETIME()");
        }

        var whereSql = string.Join(" AND ", where);

        var pageSql = $"""
            SELECT a.Subject,
                   a.Status,
                   a.RelatedEntityType,
                   a.RelatedEntityId,
                   a.DueAt,
                   a.AssignedToUserId,
                   a.CreatedAt,
                   CASE WHEN a.Status = N'Open' AND a.DueAt IS NOT NULL AND a.DueAt < SYSUTCDATETIME()
                        THEN N'Yes' ELSE N'No' END AS Overdue
            FROM activitylog.Activities a
            WHERE {whereSql}
            ORDER BY CASE WHEN a.DueAt IS NULL THEN 1 ELSE 0 END, a.DueAt, a.CreatedAt DESC
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*),
                   SUM(CASE WHEN a.Status = N'Open' AND a.DueAt IS NOT NULL AND a.DueAt < SYSUTCDATETIME() THEN 1 ELSE 0 END),
                   SUM(CASE WHEN a.Status = N'Open' THEN 1 ELSE 0 END)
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

        int total, overdueCount, openCount;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            overdueCount = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
            openCount = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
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
                    ["Subject"] = r.IsDBNull(0) ? "" : r.GetString(0),
                    ["Status"] = r.IsDBNull(1) ? "" : r.GetString(1),
                    ["RelatedEntityType"] = r.IsDBNull(2) ? "" : r.GetString(2),
                    ["RelatedEntityId"] = r.IsDBNull(3) ? null : r.GetGuid(3),
                    ["DueAt"] = r.IsDBNull(4) ? null : r.GetValue(4),
                    ["AssignedToUserId"] = r.IsDBNull(5) ? null : r.GetGuid(5),
                    ["CreatedAt"] = r.IsDBNull(6) ? null : r.GetValue(6),
                    ["Overdue"] = r.IsDBNull(7) ? "No" : r.GetString(7),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["Tasks"] = total,
                ["Open"] = openCount,
                ["Overdue"] = overdueCount,
            },
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    private static SqlParameter[] Clone(List<SqlParameter> src) =>
        src.Select(p => new SqlParameter(p.ParameterName, p.Value)).ToArray();

    private static ReportResult Empty() =>
        new([], 0, new Dictionary<string, decimal>
        {
            ["Tasks"] = 0m,
            ["Open"] = 0m,
            ["Overdue"] = 0m,
        }, DateTimeOffset.UtcNow);
}
