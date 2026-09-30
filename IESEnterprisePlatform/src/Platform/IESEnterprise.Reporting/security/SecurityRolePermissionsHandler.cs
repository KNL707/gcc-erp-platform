using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Security;

/// <summary>
/// Expands ApplicationRoles.Permissions (comma-separated / JSON raw string) into rows.
/// Tenant-scoped.
/// </summary>
public sealed class SecurityRolePermissionsHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "security.role-permissions";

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

        var where = new List<string> { "ar.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        if (request.Filters.TryGetValue("RoleName", out var roleName) && !string.IsNullOrWhiteSpace(roleName))
        {
            where.Add("ar.Name LIKE @RoleName");
            parameters.Add(new SqlParameter("@RoleName", $"%{roleName.Trim()}%"));
        }

        if (request.Filters.TryGetValue("SystemOnly", out var sys)
            && sys.Equals("Yes", StringComparison.OrdinalIgnoreCase))
        {
            where.Add("ar.IsSystemRole = 1");
        }

        var whereSql = string.Join(" AND ", where);

        // Pull roles then expand permissions in-process (Permissions format varies).
        var sql = $"""
            SELECT ar.Name, ar.ContextName, ar.IsSystemRole, ar.Permissions
            FROM security.ApplicationRoles ar
            WHERE {whereSql}
            ORDER BY ar.Name;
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

        string? permFilter = null;
        if (request.Filters.TryGetValue("Permission", out var pf) && !string.IsNullOrWhiteSpace(pf))
            permFilter = pf.Trim();

        var expanded = new List<IReadOnlyDictionary<string, object?>>();
        await using (var cmd = new SqlCommand(sql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await r.ReadAsync(cancellationToken))
            {
                var name = r.IsDBNull(0) ? "" : r.GetString(0);
                var context = r.IsDBNull(1) ? "" : r.GetString(1);
                var isSystem = !r.IsDBNull(2) && r.GetBoolean(2);
                var raw = r.IsDBNull(3) ? "" : r.GetString(3);

                foreach (var perm in SplitPermissions(raw))
                {
                    if (permFilter is not null
                        && perm.IndexOf(permFilter, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    expanded.Add(new Dictionary<string, object?>
                    {
                        ["RoleName"] = name,
                        ["ContextName"] = context,
                        ["IsSystemRole"] = isSystem ? "Yes" : "No",
                        ["Permission"] = perm,
                    });
                }
            }
        }

        var total = expanded.Count;
        var pageRows = expanded
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new ReportResult(
            Rows: pageRows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["PermissionRows"] = total,
                ["Roles"] = expanded.Select(r => r["RoleName"]?.ToString() ?? "").Distinct().Count(),
            },
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    private static IEnumerable<string> SplitPermissions(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            yield break;

        // Stored as comma-separated; also tolerate JSON array payload
        var cleaned = raw.Trim();
        if (cleaned.StartsWith('[') && cleaned.EndsWith(']'))
            cleaned = cleaned.Trim('[', ']');

        foreach (var part in cleaned.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var p = part.Trim().Trim('"', '\'');
            if (p.Length > 0)
                yield return p;
        }
    }

    private static SqlParameter[] Clone(List<SqlParameter> src) =>
        src.Select(p => new SqlParameter(p.ParameterName, p.Value)).ToArray();
}
