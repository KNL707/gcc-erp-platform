using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Composite;

/// <summary>
/// Task activities from activitylog.Activities. BU-scoped.
/// GUIDs resolved to display names (assignee, related entity).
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
        await SetTenant(conn, tenantId, cancellationToken);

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

        var raw = new List<(string Subject, string Status, string RelType, Guid? RelId, object? DueAt, Guid? AssigneeId, object? CreatedAt, string Overdue)>();
        await using (var cmd = new SqlCommand(pageSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            cmd.Parameters.Add(new SqlParameter("@Skip", (page - 1) * pageSize));
            cmd.Parameters.Add(new SqlParameter("@Take", pageSize));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await r.ReadAsync(cancellationToken))
            {
                raw.Add((
                    r.IsDBNull(0) ? "" : r.GetString(0),
                    r.IsDBNull(1) ? "" : r.GetString(1),
                    r.IsDBNull(2) ? "" : r.GetString(2),
                    r.IsDBNull(3) ? null : r.GetGuid(3),
                    r.IsDBNull(4) ? null : r.GetValue(4),
                    r.IsDBNull(5) ? null : r.GetGuid(5),
                    r.IsDBNull(6) ? null : r.GetValue(6),
                    r.IsDBNull(7) ? "No" : r.GetString(7)));
            }
        }

        var userIds = raw.Where(x => x.AssigneeId is not null).Select(x => x.AssigneeId!.Value).Distinct().ToList();
        var userNames = await LoadUserNamesAsync(tenantId, userIds, cancellationToken);

        var relatedLabels = await LoadRelatedLabelsAsync(
            tenantId,
            raw.Where(x => x.RelId is not null).Select(x => (x.RelType, x.RelId!.Value)).Distinct().ToList(),
            cancellationToken);

        var rows = raw.Select(x => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
        {
            ["Subject"] = x.Subject,
            ["Status"] = x.Status,
            ["RelatedEntityType"] = x.RelType,
            ["RelatedLabel"] = x.RelId is null
                ? ""
                : relatedLabels.GetValueOrDefault((x.RelType, x.RelId.Value), x.RelId.Value.ToString("N")[..8] + "…"),
            ["DueAt"] = x.DueAt,
            ["AssigneeName"] = x.AssigneeId is null
                ? ""
                : userNames.GetValueOrDefault(x.AssigneeId.Value, "Unknown user"),
            ["CreatedAt"] = x.CreatedAt,
            ["Overdue"] = x.Overdue,
        }).ToList();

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

    private async Task<Dictionary<Guid, string>> LoadUserNamesAsync(
        Guid tenantId, List<Guid> userIds, CancellationToken ct)
    {
        var map = new Dictionary<Guid, string>();
        if (userIds.Count == 0) return map;

        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };
        var ids = new List<string>();
        for (var i = 0; i < userIds.Count; i++)
        {
            ids.Add($"@u{i}");
            parameters.Add(new SqlParameter($"@u{i}", userIds[i]));
        }

        var sql = $"""
            SELECT u.UserId,
                   COALESCE(NULLIF(LTRIM(RTRIM(u.FullName)), N''), u.Email, N'Unknown user') AS DisplayName
            FROM security.Users u
            WHERE u.TenantId = @TenantId AND u.UserId IN ({string.Join(",", ids)});
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "security");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(ct);
        await SetTenant(conn, tenantId, ct);

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddRange(Clone(parameters));
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            map[r.GetGuid(0)] = r.IsDBNull(1) ? "Unknown user" : r.GetString(1);

        return map;
    }

    private async Task<Dictionary<(string Type, Guid Id), string>> LoadRelatedLabelsAsync(
        Guid tenantId,
        List<(string Type, Guid Id)> keys,
        CancellationToken ct)
    {
        var map = new Dictionary<(string, Guid), string>();
        if (keys.Count == 0) return map;

        var leads = keys.Where(k => k.Type.Equals("Lead", StringComparison.OrdinalIgnoreCase)).Select(k => k.Id).Distinct().ToList();
        var opps = keys.Where(k => k.Type.Equals("Opportunity", StringComparison.OrdinalIgnoreCase)).Select(k => k.Id).Distinct().ToList();
        var accounts = keys.Where(k => k.Type.Equals("Account", StringComparison.OrdinalIgnoreCase)).Select(k => k.Id).Distinct().ToList();
        var contacts = keys.Where(k => k.Type.Equals("Contact", StringComparison.OrdinalIgnoreCase)).Select(k => k.Id).Distinct().ToList();

        if (leads.Count + opps.Count + accounts.Count + contacts.Count == 0)
            return map;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "crm");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(ct);
        await SetTenant(conn, tenantId, ct);

        if (leads.Count > 0)
        {
            var (sql, pars) = InQuery(tenantId, leads,
                """
                SELECT l.LeadId,
                       COALESCE(
                         NULLIF(LTRIM(RTRIM(CONCAT(l.FirstName, N' ', l.LastName))), N''),
                         NULLIF(LTRIM(RTRIM(l.Company)), N''),
                         NULLIF(LTRIM(RTRIM(l.Description)), N''),
                         N'Lead') AS Label
                FROM crm.Leads l
                WHERE l.TenantId = @TenantId AND l.LeadId IN ({ids})
                """);
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddRange(pars);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
                map[("Lead", r.GetGuid(0))] = r.IsDBNull(1) ? "Lead" : r.GetString(1);
        }

        if (opps.Count > 0)
        {
            var (sql, pars) = InQuery(tenantId, opps,
                """
                SELECT o.OpportunityId,
                       COALESCE(NULLIF(LTRIM(RTRIM(o.Title)), N''), N'Opportunity') AS Label
                FROM crm.Opportunities o
                WHERE o.TenantId = @TenantId AND o.OpportunityId IN ({ids})
                """);
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddRange(pars);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
                map[("Opportunity", r.GetGuid(0))] = r.IsDBNull(1) ? "Opportunity" : r.GetString(1);
        }

        if (accounts.Count > 0)
        {
            var (sql, pars) = InQuery(tenantId, accounts,
                """
                SELECT a.AccountId,
                       COALESCE(NULLIF(LTRIM(RTRIM(a.Name)), N''), N'Account') AS Label
                FROM crm.Accounts a
                WHERE a.TenantId = @TenantId AND a.AccountId IN ({ids})
                """);
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddRange(pars);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
                map[("Account", r.GetGuid(0))] = r.IsDBNull(1) ? "Account" : r.GetString(1);
        }

        if (contacts.Count > 0)
        {
            var (sql, pars) = InQuery(tenantId, contacts,
                """
                SELECT c.ContactId,
                       COALESCE(
                         NULLIF(LTRIM(RTRIM(CONCAT(c.FirstName, N' ', c.LastName))), N''),
                         NULLIF(LTRIM(RTRIM(c.Email)), N''),
                         N'Contact') AS Label
                FROM crm.Contacts c
                WHERE c.TenantId = @TenantId AND c.ContactId IN ({ids})
                """);
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddRange(pars);
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
                map[("Contact", r.GetGuid(0))] = r.IsDBNull(1) ? "Contact" : r.GetString(1);
        }

        return map;
    }

    private static (string sql, SqlParameter[] parameters) InQuery(Guid tenantId, List<Guid> ids, string template)
    {
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };
        var list = new List<string>();
        for (var i = 0; i < ids.Count; i++)
        {
            list.Add($"@id{i}");
            parameters.Add(new SqlParameter($"@id{i}", ids[i]));
        }
        var sql = template.Replace("{ids}", string.Join(",", list));
        return (sql, parameters.ToArray());
    }

    private static async Task SetTenant(SqlConnection conn, Guid tenantId, CancellationToken ct)
    {
        await using var ctx = new SqlCommand(
            "EXEC sp_set_session_context @key = N'TenantId', @value = @v, @read_only = 1;", conn);
        ctx.Parameters.Add(new SqlParameter("@v", tenantId));
        await ctx.ExecuteNonQueryAsync(ct);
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
