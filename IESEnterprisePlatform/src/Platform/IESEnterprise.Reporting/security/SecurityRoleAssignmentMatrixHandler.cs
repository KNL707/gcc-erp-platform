using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Security;

/// <summary>
/// Role assignment matrix. Tenant-scoped (roles are not BU-scoped).
/// effectiveBusinessUnitIds is accepted for pipeline uniformity but not applied
/// to the user/role join — DAP coverage is a separate report.
/// </summary>
public sealed class SecurityRoleAssignmentMatrixHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "security.role-assignment-matrix";

    private const int MaxPageSize = 10_000;

    public async Task<ReportResult> RunAsync(
        ReportRequest request,
        IReadOnlyList<Guid> effectiveBusinessUnitIds,
        CancellationToken cancellationToken)
    {
        // Security role data is tenant-global; empty BU set still allows tenant report
        // once the caller is authorized. Reject only when caller has zero allowed BUs
        // and is not an admin path — pipeline already enforced permission.
        _ = effectiveBusinessUnitIds;

        var tenantId = tenant.CurrentTenantId.Value;
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var page = Math.Max(request.Page, 1);

        var where = new List<string> { "u.TenantId = @TenantId", "ura.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        if (request.Filters.TryGetValue("AssignmentStatus", out var aStatus)
            && !string.IsNullOrWhiteSpace(aStatus))
        {
            if (aStatus.Equals("Active", StringComparison.OrdinalIgnoreCase))
                where.Add("ura.RevokedAt IS NULL");
            else if (aStatus.Equals("Revoked", StringComparison.OrdinalIgnoreCase))
                where.Add("ura.RevokedAt IS NOT NULL");
            else
                throw new ArgumentException($"Invalid AssignmentStatus '{aStatus}'.");
        }

        if (request.Filters.TryGetValue("UserActive", out var uStatus)
            && !string.IsNullOrWhiteSpace(uStatus))
        {
            if (uStatus.Equals("Active", StringComparison.OrdinalIgnoreCase))
                where.Add("u.IsActive = 1");
            else if (uStatus.Equals("Inactive", StringComparison.OrdinalIgnoreCase))
                where.Add("u.IsActive = 0");
            else
                throw new ArgumentException($"Invalid UserActive '{uStatus}'.");
        }

        if (request.Filters.TryGetValue("RoleName", out var roleName)
            && !string.IsNullOrWhiteSpace(roleName))
        {
            where.Add("ar.Name LIKE @RoleName");
            parameters.Add(new SqlParameter("@RoleName", $"%{roleName.Trim()}%"));
        }

        var whereSql = string.Join(" AND ", where);

        var pageSql = $"""
            SELECT u.Email,
                   u.FullName,
                   CASE WHEN u.IsActive = 1 THEN N'Active' ELSE N'Inactive' END AS UserActive,
                   ar.Name AS RoleName,
                   ar.ContextName,
                   CASE WHEN ar.IsSystemRole = 1 THEN N'Yes' ELSE N'No' END AS IsSystemRole,
                   CASE WHEN ura.RevokedAt IS NULL THEN N'Active' ELSE N'Revoked' END AS AssignmentStatus,
                   ura.AssignedAt,
                   ura.RevokedAt
            FROM security.Users u
            INNER JOIN security.UserRoleAssignments ura ON ura.UserId = u.UserId
            INNER JOIN security.ApplicationRoles ar ON ar.RoleId = ura.ApplicationRoleId
            WHERE {whereSql}
            ORDER BY u.Email, ar.Name, ura.AssignedAt DESC
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*),
                   SUM(CASE WHEN ura.RevokedAt IS NULL THEN 1 ELSE 0 END),
                   SUM(CASE WHEN ura.RevokedAt IS NOT NULL THEN 1 ELSE 0 END),
                   COUNT(DISTINCT u.UserId)
            FROM security.Users u
            INNER JOIN security.UserRoleAssignments ura ON ura.UserId = u.UserId
            INNER JOIN security.ApplicationRoles ar ON ar.RoleId = ura.ApplicationRoleId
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

        int total, activeAssignments, revokedAssignments, distinctUsers;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            activeAssignments = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
            revokedAssignments = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
            distinctUsers = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3));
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
                    ["UserActive"] = r.IsDBNull(2) ? "" : r.GetString(2),
                    ["RoleName"] = r.IsDBNull(3) ? "" : r.GetString(3),
                    ["ContextName"] = r.IsDBNull(4) ? "" : r.GetString(4),
                    ["IsSystemRole"] = r.IsDBNull(5) ? "No" : r.GetString(5),
                    ["AssignmentStatus"] = r.IsDBNull(6) ? "" : r.GetString(6),
                    ["AssignedAt"] = r.IsDBNull(7) ? null : r.GetValue(7),
                    ["RevokedAt"] = r.IsDBNull(8) ? null : r.GetValue(8),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["Assignments"] = total,
                ["ActiveAssignments"] = activeAssignments,
                ["RevokedAssignments"] = revokedAssignments,
                ["Users"] = distinctUsers,
            },
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    private static SqlParameter[] Clone(List<SqlParameter> src) =>
        src.Select(p => new SqlParameter(p.ParameterName, p.Value)).ToArray();
}
