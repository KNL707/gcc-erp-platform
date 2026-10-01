using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Sales;

/// <summary>
/// Territory roster with assigned representatives. BU-scoped.
/// </summary>
public sealed class SalesTerritoryCoverageHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "sales.territory-coverage";

    private const int MaxPageSize = 10_000;

    private static readonly string[] AllowedTypes = ["Geographic", "Industry", "AccountBased"];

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

        var where = new List<string> { "t.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"t.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (request.Filters.TryGetValue("ActiveOnly", out var active)
            && active.Equals("Yes", StringComparison.OrdinalIgnoreCase))
        {
            where.Add("t.IsActive = 1");
            where.Add("(r.Id IS NULL OR r.IsActive = 1)");
        }

        if (request.Filters.TryGetValue("TerritoryType", out var ttype)
            && !string.IsNullOrWhiteSpace(ttype))
        {
            if (!AllowedTypes.Contains(ttype, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Invalid TerritoryType '{ttype}'.");
            where.Add("t.Type = @Type");
            parameters.Add(new SqlParameter("@Type", ttype));
        }

        var whereSql = string.Join(" AND ", where);

        var pageSql = $"""
            SELECT t.Name AS TerritoryName,
                   t.Type AS TerritoryType,
                   t.Scope,
                   CASE WHEN t.IsActive = 1 THEN N'Yes' ELSE N'No' END AS TerritoryActive,
                   r.FullName AS RepName,
                   r.Email AS RepEmail,
                   r.UserId AS RepUserId,
                   CASE WHEN r.Id IS NULL THEN N'—'
                        WHEN r.IsActive = 1 THEN N'Yes' ELSE N'No' END AS RepActive
            FROM sales.SalesTerritories t
            LEFT JOIN sales.SalesRepresentatives r ON r.SalesTerritoryId = t.Id
            WHERE {whereSql}
            ORDER BY t.Name, r.FullName
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(DISTINCT t.Id),
                   COUNT(DISTINCT CASE WHEN r.IsActive = 1 THEN r.UserId END),
                   SUM(CASE WHEN t.IsActive = 1 THEN 1 ELSE 0 END),
                   COUNT(*)
            FROM sales.SalesTerritories t
            LEFT JOIN sales.SalesRepresentatives r ON r.SalesTerritoryId = t.Id
            WHERE {whereSql};
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "sales");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(cancellationToken);

        await using (var ctx = new SqlCommand(
            "EXEC sp_set_session_context @key = N'TenantId', @value = @v, @read_only = 1;", conn))
        {
            ctx.Parameters.Add(new SqlParameter("@v", tenantId));
            await ctx.ExecuteNonQueryAsync(cancellationToken);
        }

        int territories, activeReps, activeTerritoryRows, rowsTotal;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            territories = r.IsDBNull(0) ? 0 : Convert.ToInt32(r.GetValue(0));
            activeReps = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
            activeTerritoryRows = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
            rowsTotal = r.GetInt32(3);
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
                    ["TerritoryName"] = r.IsDBNull(0) ? "" : r.GetString(0),
                    ["TerritoryType"] = r.IsDBNull(1) ? "" : r.GetString(1),
                    ["Scope"] = r.IsDBNull(2) ? "" : r.GetString(2),
                    ["TerritoryActive"] = r.IsDBNull(3) ? "No" : r.GetString(3),
                    ["RepName"] = r.IsDBNull(4) ? "" : r.GetString(4),
                    ["RepEmail"] = r.IsDBNull(5) ? "" : r.GetString(5),
                    ["RepUserId"] = r.IsDBNull(6) ? null : r.GetGuid(6),
                    ["RepActive"] = r.IsDBNull(7) ? "—" : r.GetString(7),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: rowsTotal,
            Totals: new Dictionary<string, decimal>
            {
                ["Territories"] = territories,
                ["ActiveReps"] = activeReps,
                ["Rows"] = rowsTotal,
            },
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    private static SqlParameter[] Clone(List<SqlParameter> src) =>
        src.Select(p => new SqlParameter(p.ParameterName, p.Value)).ToArray();

    private static ReportResult Empty() =>
        new([], 0, new Dictionary<string, decimal>
        {
            ["Territories"] = 0m,
            ["ActiveReps"] = 0m,
            ["Rows"] = 0m,
        }, DateTimeOffset.UtcNow);
}
