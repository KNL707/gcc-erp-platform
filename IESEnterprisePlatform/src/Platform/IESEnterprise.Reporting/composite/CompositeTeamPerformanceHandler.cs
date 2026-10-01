using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Composite;

/// <summary>
/// Manager team performance: merges security users, sales territory reps,
/// CRM lead/opportunity ownership, sales quotes, and activitylog touches.
/// Composition is in-process (no cross-schema SQL joins).
///
/// Attribution notes:
/// - Leads have no AssignedTo — use QualifiedByUserId; CampaignLeads = qualified
///   leads that originated from a campaign response (CampaignResponseId not null).
/// - Opportunities use AssignedToUserId.
/// - Quotes use SalesRepUserId.
/// - Campaign tables lack CreatedByUserId — marketing effort is approximated via
///   WhatsApp/Note activity + campaign-sourced lead qualifications.
/// - Activity AssignedToUserId can reference inactive/system users; those are
///   resolved from security.Users after metric load. Rows that still have no
///   name/email are dropped (blank grid row).
/// </summary>
public sealed class CompositeTeamPerformanceHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "composite.team-performance";

    private const int MaxPageSize = 10_000;

    private sealed class UserRow
    {
        public Guid UserId;
        public string FullName = "";
        public string Email = "";
        public bool IsActive;
        public string Roles = "";
        public string Territories = "";
        public bool IsSalesRep;
        public bool IsMarketing;
        public int LeadsQualified;
        public int CampaignLeads;
        public int Opportunities;
        public int OpenOpps;
        public int WonOpps;
        public decimal PipelineValue;
        public int Quotes;
        public int AcceptedQuotes;
        public int OpenTasks;
        public int OverdueTasks;
        public int Calls;
        public int Meetings;
        public int WhatsAppTouches;
        public int ActivityTotal;
    }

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

        var activeOnly = !request.Filters.TryGetValue("ActiveUsersOnly", out var ao)
                         || ao.Equals("Yes", StringComparison.OrdinalIgnoreCase);

        var focus = "All";
        if (request.Filters.TryGetValue("Focus", out var f) && !string.IsNullOrWhiteSpace(f))
            focus = f.Trim();

        DateTime? from = null, toExclusive = null;
        if (TryDate(request.Filters, "FromDate", out var fromDt))
            from = fromDt;
        if (TryDate(request.Filters, "ToDate", out var toDt))
            toExclusive = toDt.AddDays(1);

        var byUser = new Dictionary<Guid, UserRow>();

        await LoadUsersAsync(byUser, tenantId, activeOnly, cancellationToken);
        await LoadTerritoryRepsAsync(byUser, tenantId, effectiveBusinessUnitIds, cancellationToken);
        await LoadCrmMetricsAsync(byUser, tenantId, effectiveBusinessUnitIds, from, toExclusive, cancellationToken);
        await LoadQuoteMetricsAsync(byUser, tenantId, effectiveBusinessUnitIds, from, toExclusive, cancellationToken);
        await LoadActivityMetricsAsync(byUser, tenantId, effectiveBusinessUnitIds, from, toExclusive, cancellationToken);

        // Activity/CRM metrics can introduce UserIds not loaded when ActiveUsersOnly=Yes
        // (inactive users) or system accounts. Resolve identity for those orphans.
        await ResolveMissingIdentitiesAsync(byUser, tenantId, cancellationToken);

        foreach (var u in byUser.Values)
        {
            if (u.Roles.Contains("Market", StringComparison.OrdinalIgnoreCase)
                || u.Roles.Contains("Campaign", StringComparison.OrdinalIgnoreCase)
                || u.Roles.Contains("SDR", StringComparison.OrdinalIgnoreCase)
                || u.CampaignLeads > 0
                || u.WhatsAppTouches > 0)
            {
                u.IsMarketing = true;
            }

            if (u.Roles.Contains("Sales", StringComparison.OrdinalIgnoreCase)
                || u.IsSalesRep
                || u.Opportunities > 0
                || u.Quotes > 0)
            {
                u.IsSalesRep = true;
            }
        }

        IEnumerable<UserRow> query = byUser.Values;

        // Drop Guid.Empty and rows with no displayable identity (blank Name/Email in grid)
        query = query.Where(u =>
            u.UserId != Guid.Empty
            && (!string.IsNullOrWhiteSpace(u.FullName) || !string.IsNullOrWhiteSpace(u.Email)));

        // When ActiveUsersOnly is on, drop resolved-but-inactive orphans unless they
        // already came from the active user load (IsActive true).
        if (activeOnly)
            query = query.Where(u => u.IsActive);

        query = query.Where(u =>
            u.IsSalesRep || u.IsMarketing
            || u.LeadsQualified > 0 || u.Opportunities > 0 || u.Quotes > 0 || u.ActivityTotal > 0);

        if (focus.Equals("Sales", StringComparison.OrdinalIgnoreCase))
            query = query.Where(u => u.IsSalesRep);
        else if (focus.Equals("Marketing", StringComparison.OrdinalIgnoreCase))
            query = query.Where(u => u.IsMarketing);

        var list = query
            .OrderByDescending(u => u.PipelineValue)
            .ThenByDescending(u => u.ActivityTotal)
            .ThenBy(u => u.FullName)
            .ToList();

        var total = list.Count;
        var pageRows = list
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
            {
                ["UserId"] = u.UserId,
                ["FullName"] = string.IsNullOrWhiteSpace(u.FullName) ? u.Email : u.FullName,
                ["Email"] = u.Email,
                ["Focus"] = (u.IsSalesRep, u.IsMarketing) switch
                {
                    (true, true) => "Sales + Marketing",
                    (true, false) => "Sales",
                    (false, true) => "Marketing",
                    _ => "Other",
                },
                ["Roles"] = u.Roles,
                ["Territories"] = u.Territories,
                ["LeadsQualified"] = u.LeadsQualified,
                ["CampaignLeads"] = u.CampaignLeads,
                ["Opportunities"] = u.Opportunities,
                ["OpenOpps"] = u.OpenOpps,
                ["WonOpps"] = u.WonOpps,
                ["PipelineValue"] = u.PipelineValue,
                ["Quotes"] = u.Quotes,
                ["AcceptedQuotes"] = u.AcceptedQuotes,
                ["OpenTasks"] = u.OpenTasks,
                ["OverdueTasks"] = u.OverdueTasks,
                ["Calls"] = u.Calls,
                ["Meetings"] = u.Meetings,
                ["WhatsAppTouches"] = u.WhatsAppTouches,
                ["ActivityTotal"] = u.ActivityTotal,
            })
            .ToList();

        return new ReportResult(
            Rows: pageRows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["People"] = total,
                ["LeadsQualified"] = list.Sum(u => u.LeadsQualified),
                ["CampaignLeads"] = list.Sum(u => u.CampaignLeads),
                ["Opportunities"] = list.Sum(u => u.Opportunities),
                ["PipelineValue"] = list.Sum(u => u.PipelineValue),
                ["Quotes"] = list.Sum(u => u.Quotes),
                ["OpenTasks"] = list.Sum(u => u.OpenTasks),
                ["WhatsAppTouches"] = list.Sum(u => u.WhatsAppTouches),
            },
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    private async Task LoadUsersAsync(
        Dictionary<Guid, UserRow> byUser,
        Guid tenantId,
        bool activeOnly,
        CancellationToken ct)
    {
        var sql = """
            SELECT u.UserId, u.FullName, u.Email, u.IsActive,
                   COALESCE(roles.RoleNames, N'') AS RoleNames
            FROM security.Users u
            LEFT JOIN (
                SELECT ura.UserId,
                       STRING_AGG(ar.Name, N', ') WITHIN GROUP (ORDER BY ar.Name) AS RoleNames
                FROM security.UserRoleAssignments ura
                INNER JOIN security.ApplicationRoles ar ON ar.RoleId = ura.ApplicationRoleId
                WHERE ura.TenantId = @TenantId AND ura.RevokedAt IS NULL
                GROUP BY ura.UserId
            ) roles ON roles.UserId = u.UserId
            WHERE u.TenantId = @TenantId
            """ + (activeOnly ? " AND u.IsActive = 1" : "");

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "security");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(ct);
        await SetTenantContext(conn, tenantId, ct);

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add(new SqlParameter("@TenantId", tenantId));
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var id = r.GetGuid(0);
            byUser[id] = new UserRow
            {
                UserId = id,
                FullName = r.IsDBNull(1) ? "" : r.GetString(1),
                Email = r.IsDBNull(2) ? "" : r.GetString(2),
                IsActive = !r.IsDBNull(3) && r.GetBoolean(3),
                Roles = r.IsDBNull(4) ? "" : r.GetString(4),
            };
        }
    }

    /// <summary>
    /// Fill name/email/roles for UserIds introduced only via activity/CRM/quotes
    /// (e.g. inactive users skipped by ActiveUsersOnly, or missing from first load).
    /// </summary>
    private async Task ResolveMissingIdentitiesAsync(
        Dictionary<Guid, UserRow> byUser,
        Guid tenantId,
        CancellationToken ct)
    {
        var missing = byUser.Values
            .Where(u => u.UserId != Guid.Empty
                        && string.IsNullOrWhiteSpace(u.FullName)
                        && string.IsNullOrWhiteSpace(u.Email))
            .Select(u => u.UserId)
            .Distinct()
            .ToList();

        if (missing.Count == 0)
            return;

        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };
        var idParams = new List<string>();
        for (var i = 0; i < missing.Count; i++)
        {
            idParams.Add($"@u{i}");
            parameters.Add(new SqlParameter($"@u{i}", missing[i]));
        }

        var sql = $"""
            SELECT u.UserId, u.FullName, u.Email, u.IsActive,
                   COALESCE(roles.RoleNames, N'') AS RoleNames
            FROM security.Users u
            LEFT JOIN (
                SELECT ura.UserId,
                       STRING_AGG(ar.Name, N', ') WITHIN GROUP (ORDER BY ar.Name) AS RoleNames
                FROM security.UserRoleAssignments ura
                INNER JOIN security.ApplicationRoles ar ON ar.RoleId = ura.ApplicationRoleId
                WHERE ura.TenantId = @TenantId AND ura.RevokedAt IS NULL
                GROUP BY ura.UserId
            ) roles ON roles.UserId = u.UserId
            WHERE u.TenantId = @TenantId
              AND u.UserId IN ({string.Join(",", idParams)});
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "security");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(ct);
        await SetTenantContext(conn, tenantId, ct);

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddRange(Clone(parameters));
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var id = r.GetGuid(0);
            if (!byUser.TryGetValue(id, out var row))
                continue;

            row.FullName = r.IsDBNull(1) ? row.FullName : r.GetString(1);
            row.Email = r.IsDBNull(2) ? row.Email : r.GetString(2);
            row.IsActive = !r.IsDBNull(3) && r.GetBoolean(3);
            if (string.IsNullOrWhiteSpace(row.Roles))
                row.Roles = r.IsDBNull(4) ? "" : r.GetString(4);
        }
    }

    private async Task LoadTerritoryRepsAsync(
        Dictionary<Guid, UserRow> byUser,
        Guid tenantId,
        IReadOnlyList<Guid> buIds,
        CancellationToken ct)
    {
        var buParams = new List<string>();
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };
        for (var i = 0; i < buIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", buIds[i]));
        }

        var sql = $"""
            SELECT r.UserId, r.FullName, r.Email, t.Name AS TerritoryName
            FROM sales.SalesRepresentatives r
            INNER JOIN sales.SalesTerritories t ON t.Id = r.SalesTerritoryId
            WHERE t.TenantId = @TenantId
              AND t.BusinessUnitId IN ({string.Join(",", buParams)})
              AND r.IsActive = 1
              AND t.IsActive = 1;
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "sales");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(ct);
        await SetTenantContext(conn, tenantId, ct);

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddRange(Clone(parameters));
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var id = r.GetGuid(0);
            var name = r.IsDBNull(1) ? "" : r.GetString(1);
            var email = r.IsDBNull(2) ? "" : r.GetString(2);
            var territory = r.IsDBNull(3) ? "" : r.GetString(3);

            if (!byUser.TryGetValue(id, out var row))
            {
                row = new UserRow { UserId = id, FullName = name, Email = email, IsActive = true };
                byUser[id] = row;
            }

            row.IsSalesRep = true;
            if (string.IsNullOrWhiteSpace(row.FullName))
                row.FullName = name;
            if (string.IsNullOrWhiteSpace(row.Email))
                row.Email = email;
            row.Territories = string.IsNullOrEmpty(row.Territories)
                ? territory
                : row.Territories.Contains(territory, StringComparison.OrdinalIgnoreCase)
                    ? row.Territories
                    : row.Territories + ", " + territory;
        }
    }

    private async Task LoadCrmMetricsAsync(
        Dictionary<Guid, UserRow> byUser,
        Guid tenantId,
        IReadOnlyList<Guid> buIds,
        DateTime? from,
        DateTime? toExclusive,
        CancellationToken ct)
    {
        var (buSql, parameters) = BuClause(tenantId, buIds, "o.BusinessUnitId");

        var oppWhere = new List<string> { "o.TenantId = @TenantId", buSql, "o.AssignedToUserId IS NOT NULL" };
        if (from is not null)
        {
            oppWhere.Add("o.CreatedAt >= @From");
            parameters.Add(new SqlParameter("@From", from.Value));
        }
        if (toExclusive is not null)
        {
            oppWhere.Add("o.CreatedAt < @To");
            parameters.Add(new SqlParameter("@To", toExclusive.Value));
        }

        var oppSql = $"""
            SELECT o.AssignedToUserId,
                   MAX(o.AssignedToUserName) AS DisplayName,
                   COUNT(*) AS Opportunities,
                   SUM(CASE WHEN o.Status NOT IN (N'ClosedWon', N'ClosedLost') THEN 1 ELSE 0 END) AS OpenOpps,
                   SUM(CASE WHEN o.Status = N'ClosedWon' THEN 1 ELSE 0 END) AS WonOpps,
                   COALESCE(SUM(CASE WHEN o.Status NOT IN (N'ClosedWon', N'ClosedLost')
                                     THEN o.EstimatedValue ELSE 0 END), 0) AS PipelineValue
            FROM crm.Opportunities o
            WHERE {string.Join(" AND ", oppWhere)}
            GROUP BY o.AssignedToUserId;
            """;

        var leadParams = new List<SqlParameter> { new("@TenantId", tenantId) };
        var leadBuList = new List<string>();
        for (var i = 0; i < buIds.Count; i++)
        {
            leadBuList.Add($"@bu{i}");
            leadParams.Add(new SqlParameter($"@bu{i}", buIds[i]));
        }

        var leadWhere = new List<string>
        {
            "l.TenantId = @TenantId",
            $"l.BusinessUnitId IN ({string.Join(",", leadBuList)})",
            "l.QualifiedByUserId IS NOT NULL"
        };
        if (from is not null)
        {
            leadWhere.Add("l.QualifiedAt >= @From");
            leadParams.Add(new SqlParameter("@From", from.Value));
        }
        if (toExclusive is not null)
        {
            leadWhere.Add("l.QualifiedAt < @To");
            leadParams.Add(new SqlParameter("@To", toExclusive.Value));
        }

        var leadSql = $"""
            SELECT l.QualifiedByUserId,
                   COUNT(*) AS LeadsQualified,
                   SUM(CASE WHEN l.CampaignResponseId IS NOT NULL THEN 1 ELSE 0 END) AS CampaignLeads
            FROM crm.Leads l
            WHERE {string.Join(" AND ", leadWhere)}
            GROUP BY l.QualifiedByUserId;
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "crm");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(ct);
        await SetTenantContext(conn, tenantId, ct);

        await using (var cmd = new SqlCommand(oppSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                var id = r.GetGuid(0);
                if (id == Guid.Empty) continue;
                var name = r.IsDBNull(1) ? "" : r.GetString(1);
                var row = Ensure(byUser, id, name);
                row.Opportunities = Convert.ToInt32(r.GetValue(2));
                row.OpenOpps = Convert.ToInt32(r.GetValue(3));
                row.WonOpps = Convert.ToInt32(r.GetValue(4));
                row.PipelineValue = Convert.ToDecimal(r.GetValue(5));
            }
        }

        await using (var cmd = new SqlCommand(leadSql, conn))
        {
            cmd.Parameters.AddRange(Clone(leadParams));
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                var id = r.GetGuid(0);
                if (id == Guid.Empty) continue;
                var row = Ensure(byUser, id, "");
                row.LeadsQualified = Convert.ToInt32(r.GetValue(1));
                row.CampaignLeads = Convert.ToInt32(r.GetValue(2));
            }
        }
    }

    private async Task LoadQuoteMetricsAsync(
        Dictionary<Guid, UserRow> byUser,
        Guid tenantId,
        IReadOnlyList<Guid> buIds,
        DateTime? from,
        DateTime? toExclusive,
        CancellationToken ct)
    {
        var buList = new List<string>();
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };
        for (var i = 0; i < buIds.Count; i++)
        {
            buList.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", buIds[i]));
        }

        var where = new List<string>
        {
            "q.TenantId = @TenantId",
            $"q.BusinessUnitId IN ({string.Join(",", buList)})",
            "q.SalesRepUserId IS NOT NULL"
        };
        if (from is not null)
        {
            where.Add("q.ValidUntil >= @From");
            parameters.Add(new SqlParameter("@From", from.Value));
        }
        if (toExclusive is not null)
        {
            where.Add("q.ValidUntil < @To");
            parameters.Add(new SqlParameter("@To", toExclusive.Value));
        }

        var sql = $"""
            SELECT q.SalesRepUserId,
                   COUNT(*) AS Quotes,
                   SUM(CASE WHEN q.Status = N'Accepted' THEN 1 ELSE 0 END) AS AcceptedQuotes
            FROM sales.Quotes q
            WHERE {string.Join(" AND ", where)}
            GROUP BY q.SalesRepUserId;
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "sales");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(ct);
        await SetTenantContext(conn, tenantId, ct);

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddRange(Clone(parameters));
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var id = r.GetGuid(0);
            if (id == Guid.Empty) continue;
            var row = Ensure(byUser, id, "");
            row.Quotes = Convert.ToInt32(r.GetValue(1));
            row.AcceptedQuotes = Convert.ToInt32(r.GetValue(2));
        }
    }

    private async Task LoadActivityMetricsAsync(
        Dictionary<Guid, UserRow> byUser,
        Guid tenantId,
        IReadOnlyList<Guid> buIds,
        DateTime? from,
        DateTime? toExclusive,
        CancellationToken ct)
    {
        var buList = new List<string>();
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };
        for (var i = 0; i < buIds.Count; i++)
        {
            buList.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", buIds[i]));
        }

        var where = new List<string>
        {
            "a.TenantId = @TenantId",
            $"a.BusinessUnitId IN ({string.Join(",", buList)})",
            "a.IsDeleted = 0",
            "a.AssignedToUserId <> '00000000-0000-0000-0000-000000000000'"
        };
        if (from is not null)
        {
            where.Add("a.CreatedAt >= @From");
            parameters.Add(new SqlParameter("@From", from.Value));
        }
        if (toExclusive is not null)
        {
            where.Add("a.CreatedAt < @To");
            parameters.Add(new SqlParameter("@To", toExclusive.Value));
        }

        var sql = $"""
            SELECT a.AssignedToUserId,
                   COUNT(*) AS ActivityTotal,
                   SUM(CASE WHEN a.Type = N'Task' AND a.Status = N'Open' THEN 1 ELSE 0 END) AS OpenTasks,
                   SUM(CASE WHEN a.Type = N'Task' AND a.Status = N'Open'
                             AND a.DueAt IS NOT NULL AND a.DueAt < SYSUTCDATETIME() THEN 1 ELSE 0 END) AS OverdueTasks,
                   SUM(CASE WHEN a.Type = N'Call' THEN 1 ELSE 0 END) AS Calls,
                   SUM(CASE WHEN a.Type = N'Meeting' THEN 1 ELSE 0 END) AS Meetings,
                   SUM(CASE WHEN a.Type = N'WhatsAppMessage' THEN 1 ELSE 0 END) AS WhatsAppTouches
            FROM activitylog.Activities a
            WHERE {string.Join(" AND ", where)}
            GROUP BY a.AssignedToUserId;
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "activitylog");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(ct);
        await SetTenantContext(conn, tenantId, ct);

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddRange(Clone(parameters));
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var id = r.GetGuid(0);
            if (id == Guid.Empty) continue;
            var row = Ensure(byUser, id, "");
            row.ActivityTotal = Convert.ToInt32(r.GetValue(1));
            row.OpenTasks = Convert.ToInt32(r.GetValue(2));
            row.OverdueTasks = Convert.ToInt32(r.GetValue(3));
            row.Calls = Convert.ToInt32(r.GetValue(4));
            row.Meetings = Convert.ToInt32(r.GetValue(5));
            row.WhatsAppTouches = Convert.ToInt32(r.GetValue(6));
        }
    }

    private static UserRow Ensure(Dictionary<Guid, UserRow> byUser, Guid id, string name)
    {
        if (!byUser.TryGetValue(id, out var row))
        {
            row = new UserRow { UserId = id, FullName = name, IsActive = true };
            byUser[id] = row;
        }
        else if (string.IsNullOrWhiteSpace(row.FullName) && !string.IsNullOrWhiteSpace(name))
        {
            row.FullName = name;
        }
        return row;
    }

    private static (string sql, List<SqlParameter> parameters) BuClause(
        Guid tenantId, IReadOnlyList<Guid> buIds, string column)
    {
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };
        var list = new List<string>();
        for (var i = 0; i < buIds.Count; i++)
        {
            list.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", buIds[i]));
        }
        return ($"{column} IN ({string.Join(",", list)})", parameters);
    }

    private static async Task SetTenantContext(SqlConnection conn, Guid tenantId, CancellationToken ct)
    {
        await using var ctx = new SqlCommand(
            "EXEC sp_set_session_context @key = N'TenantId', @value = @v, @read_only = 1;", conn);
        ctx.Parameters.Add(new SqlParameter("@v", tenantId));
        await ctx.ExecuteNonQueryAsync(ct);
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
            ["People"] = 0m,
            ["LeadsQualified"] = 0m,
            ["CampaignLeads"] = 0m,
            ["Opportunities"] = 0m,
            ["PipelineValue"] = 0m,
            ["Quotes"] = 0m,
            ["OpenTasks"] = 0m,
            ["WhatsAppTouches"] = 0m,
        }, DateTimeOffset.UtcNow);
}
