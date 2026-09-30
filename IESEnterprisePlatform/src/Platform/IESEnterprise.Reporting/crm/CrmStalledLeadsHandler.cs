using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Crm;

/// <summary>
/// Open leads older than MinDaysOpen (default 14). Excludes Disqualified.
/// BU-scoped via effectiveBusinessUnitIds.
/// </summary>
public sealed class CrmStalledLeadsHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "crm.stalled-leads";

    private const int MaxPageSize = 10_000;
    private const int DefaultMinDays = 14;

    private static readonly string[] AllowedStatuses = ["New", "Working", "Qualified"];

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

        var minDays = DefaultMinDays;
        if (request.Filters.TryGetValue("MinDaysOpen", out var minRaw)
            && int.TryParse(minRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            && parsed > 0)
        {
            minDays = Math.Min(parsed, 3650);
        }

        var where = new List<string>
        {
            "l.TenantId = @TenantId",
            "l.Status <> N'Disqualified'",
            "l.CreatedAt <= @Cutoff"
        };
        var parameters = new List<SqlParameter>
        {
            new("@TenantId", tenantId),
            new("@Cutoff", DateTime.UtcNow.Date.AddDays(-minDays))
        };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"l.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (request.Filters.TryGetValue("Status", out var status) && !string.IsNullOrWhiteSpace(status))
        {
            if (!AllowedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Invalid Status '{status}'.");
            where.Add("l.Status = @Status");
            parameters.Add(new SqlParameter("@Status", status));
        }

        var whereSql = string.Join(" AND ", where);

        var pageSql = $"""
            SELECT l.LeadId,
                   COALESCE(NULLIF(LTRIM(RTRIM(CONCAT(l.FirstName, ' ', l.LastName))), ''), l.Description) AS Name,
                   l.Status,
                   l.CreatedAt,
                   DATEDIFF(day, l.CreatedAt, SYSUTCDATETIME()) AS DaysOpen,
                   l.EstimatedBudget AS EstimatedValue
            FROM crm.Leads l
            WHERE {whereSql}
            ORDER BY DaysOpen DESC, l.CreatedAt
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*),
                   COALESCE(SUM(l.EstimatedBudget), 0),
                   COALESCE(AVG(CAST(DATEDIFF(day, l.CreatedAt, SYSUTCDATETIME()) AS float)), 0)
            FROM crm.Leads l
            WHERE {whereSql};
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "crm");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(cancellationToken);

        await using (var ctx = new SqlCommand(
            "EXEC sp_set_session_context @key = N'TenantId', @value = @v, @read_only = 1;", conn))
        {
            ctx.Parameters.Add(new SqlParameter("@v", tenantId));
            await ctx.ExecuteNonQueryAsync(cancellationToken);
        }

        int total;
        decimal valueSum, avgDays;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            valueSum = r.IsDBNull(1) ? 0m : Convert.ToDecimal(r.GetValue(1));
            avgDays = r.IsDBNull(2) ? 0m : Convert.ToDecimal(r.GetValue(2));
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
                    ["LeadId"] = r.GetGuid(0),
                    ["Name"] = r.IsDBNull(1) ? "" : r.GetString(1),
                    ["Status"] = r.IsDBNull(2) ? "" : r.GetString(2),
                    ["CreatedAt"] = r.GetValue(3),
                    ["DaysOpen"] = r.IsDBNull(4) ? 0 : Convert.ToInt32(r.GetValue(4)),
                    ["EstimatedValue"] = r.IsDBNull(5) ? null : r.GetDecimal(5),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["StalledLeads"] = total,
                ["EstimatedValue"] = valueSum,
                ["AvgDaysOpen"] = Math.Round(avgDays, 1),
            },
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    private static SqlParameter[] Clone(List<SqlParameter> src) =>
        src.Select(p => new SqlParameter(p.ParameterName, p.Value)).ToArray();

    private static ReportResult Empty() =>
        new([], 0, new Dictionary<string, decimal>
        {
            ["StalledLeads"] = 0m,
            ["EstimatedValue"] = 0m,
            ["AvgDaysOpen"] = 0m,
        }, DateTimeOffset.UtcNow);
}
