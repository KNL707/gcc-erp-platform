using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Enterprise;

/// <summary>
/// Business unit directory restricted to effectiveBusinessUnitIds (rule 5.51).
/// PK column is BusinessUnitId (not Id).
/// </summary>
public sealed class EnterpriseBuDirectoryHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "enterprise.bu-directory";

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

        var where = new List<string> { "b.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"b.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (request.Filters.TryGetValue("Status", out var status) && !string.IsNullOrWhiteSpace(status))
        {
            if (status.Equals("Active", StringComparison.OrdinalIgnoreCase))
                where.Add("b.IsActive = 1");
            else if (status.Equals("Inactive", StringComparison.OrdinalIgnoreCase))
                where.Add("b.IsActive = 0");
            else
                throw new ArgumentException($"Invalid Status '{status}'.");
        }

        if (request.Filters.TryGetValue("PrimaryOnly", out var primary)
            && primary.Equals("Yes", StringComparison.OrdinalIgnoreCase))
        {
            where.Add("b.IsPrimary = 1");
        }

        var whereSql = string.Join(" AND ", where);

        var pageSql = $"""
            SELECT b.Name,
                   b.Description,
                   CASE WHEN b.IsActive = 1 THEN N'Active' ELSE N'Inactive' END AS Status,
                   CASE WHEN b.IsPrimary = 1 THEN N'Yes' ELSE N'No' END AS IsPrimary,
                   b.DivisionId,
                   b.LegalReportingUnitId,
                   b.CreatedAt
            FROM enterprise.BusinessUnits b
            WHERE {whereSql}
            ORDER BY b.IsPrimary DESC, b.Name
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*),
                   SUM(CASE WHEN b.IsActive = 1 THEN 1 ELSE 0 END),
                   SUM(CASE WHEN b.IsPrimary = 1 THEN 1 ELSE 0 END)
            FROM enterprise.BusinessUnits b
            WHERE {whereSql};
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "enterprise");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(cancellationToken);

        await using (var ctx = new SqlCommand(
            "EXEC sp_set_session_context @key = N'TenantId', @value = @v, @read_only = 1;", conn))
        {
            ctx.Parameters.Add(new SqlParameter("@v", tenantId));
            await ctx.ExecuteNonQueryAsync(cancellationToken);
        }

        int total, active, primaryCount;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            active = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
            primaryCount = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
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
                    ["Name"] = r.IsDBNull(0) ? "" : r.GetString(0),
                    ["Description"] = r.IsDBNull(1) ? "" : r.GetString(1),
                    ["Status"] = r.IsDBNull(2) ? "" : r.GetString(2),
                    ["IsPrimary"] = r.IsDBNull(3) ? "No" : r.GetString(3),
                    ["DivisionId"] = r.IsDBNull(4) ? null : r.GetGuid(4),
                    ["LegalReportingUnitId"] = r.IsDBNull(5) ? null : r.GetGuid(5),
                    ["CreatedAt"] = r.GetValue(6),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["BusinessUnits"] = total,
                ["Active"] = active,
                ["Primary"] = primaryCount,
            },
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    private static SqlParameter[] Clone(List<SqlParameter> src) =>
        src.Select(p => new SqlParameter(p.ParameterName, p.Value)).ToArray();

    private static ReportResult Empty() =>
        new([], 0, new Dictionary<string, decimal>
        {
            ["BusinessUnits"] = 0m,
            ["Active"] = 0m,
            ["Primary"] = 0m,
        }, DateTimeOffset.UtcNow);
}
