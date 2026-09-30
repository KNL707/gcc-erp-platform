using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Security;

/// <summary>
/// Tenant user directory with active role count and DAP coverage.
/// Supports access-review filter for users without any data-access policy.
/// </summary>
public sealed class SecurityUserDirectoryHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "security.user-directory";

    private const int MaxPageSize = 10_000;

    public async Task<ReportResult> RunAsync(
        ReportRequest request,
        IReadOnlyList<Guid> effectiveBusinessUnitIds,
        CancellationToken cancellationToken)
    {
        _ = effectiveBusinessUnitIds;

        var tenantId = tenant.CurrentTenantId.Value;
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var page = Math.Max(request.Page, 1);

        var where = new List<string> { "u.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        if (request.Filters.TryGetValue("Status", out var status) && !string.IsNullOrWhiteSpace(status))
        {
            if (status.Equals("Active", StringComparison.OrdinalIgnoreCase))
                where.Add("u.IsActive = 1");
            else if (status.Equals("Inactive", StringComparison.OrdinalIgnoreCase))
                where.Add("u.IsActive = 0");
            else
                throw new ArgumentException($"Invalid Status '{status}'.");
        }

        if (request.Filters.TryGetValue("MissingDap", out var dap) && !string.IsNullOrWhiteSpace(dap))
        {
            if (dap.Equals("Missing DAP", StringComparison.OrdinalIgnoreCase))
                where.Add("COALESCE(d.DapCount, 0) = 0");
            else if (dap.Equals("Has DAP", StringComparison.OrdinalIgnoreCase))
                where.Add("COALESCE(d.DapCount, 0) > 0");
            else
                throw new ArgumentException($"Invalid MissingDap '{dap}'.");
        }

        var whereSql = string.Join(" AND ", where);

        var pageSql = $"""
            SELECT u.Email,
                   u.FullName,
                   CASE WHEN u.IsActive = 1 THEN N'Active' ELSE N'Inactive' END AS Status,
                   COALESCE(r.ActiveRoles, 0) AS ActiveRoles,
                   COALESCE(d.DapCount, 0) AS DapCount,
                   u.CreatedAt,
                   u.LastLoginAt
            FROM security.Users u
            LEFT JOIN (
                SELECT ura.UserId, COUNT(*) AS ActiveRoles
                FROM security.UserRoleAssignments ura
                WHERE ura.TenantId = @TenantId AND ura.RevokedAt IS NULL
                GROUP BY ura.UserId
            ) r ON r.UserId = u.UserId
            LEFT JOIN (
                SELECT ud.UserId, COUNT(*) AS DapCount
                FROM security.UserDataAccessPolicies ud
                WHERE ud.TenantId = @TenantId
                GROUP BY ud.UserId
            ) d ON d.UserId = u.UserId
            WHERE {whereSql}
            ORDER BY u.Email
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*),
                   SUM(CASE WHEN u.IsActive = 1 THEN 1 ELSE 0 END),
                   SUM(CASE WHEN COALESCE(d.DapCount, 0) = 0 THEN 1 ELSE 0 END),
                   SUM(CASE WHEN COALESCE(r.ActiveRoles, 0) = 0 THEN 1 ELSE 0 END)
            FROM security.Users u
            LEFT JOIN (
                SELECT ura.UserId, COUNT(*) AS ActiveRoles
                FROM security.UserRoleAssignments ura
                WHERE ura.TenantId = @TenantId AND ura.RevokedAt IS NULL
                GROUP BY ura.UserId
            ) r ON r.UserId = u.UserId
            LEFT JOIN (
                SELECT ud.UserId, COUNT(*) AS DapCount
                FROM security.UserDataAccessPolicies ud
                WHERE ud.TenantId = @TenantId
                GROUP BY ud.UserId
            ) d ON d.UserId = u.UserId
            WHERE {whereSql};
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "security");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(cancellationToken);

        await using (var ctx = new SqlCommand(
            "EXEC sp_set_session_context @key = N'TenantId', @value = @v, @read_only = 1;", conn))
        {
            ctx.Parameters.Add(new SqlParameter("@v", tenantId));
            await ctx.ExecuteNonQueryAsync(cancellationToken);
        }

        int total, activeUsers, missingDap, noRoles;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            activeUsers = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
            missingDap = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
            noRoles = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3));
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
                    ["Email"] = r.IsDBNull(0) ? "" : r.GetString(0),
                    ["FullName"] = r.IsDBNull(1) ? "" : r.GetString(1),
                    ["Status"] = r.IsDBNull(2) ? "" : r.GetString(2),
                    ["ActiveRoles"] = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3)),
                    ["DapCount"] = r.IsDBNull(4) ? 0 : Convert.ToInt32(r.GetValue(4)),
                    ["CreatedAt"] = r.IsDBNull(5) ? null : r.GetValue(5),
                    ["LastLoginAt"] = r.IsDBNull(6) ? null : r.GetValue(6),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["Users"] = total,
                ["ActiveUsers"] = activeUsers,
                ["MissingDap"] = missingDap,
                ["NoRoles"] = noRoles,
            },
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    private static SqlParameter[] Clone(List<SqlParameter> src) =>
        src.Select(p => new SqlParameter(p.ParameterName, p.Value)).ToArray();
}
