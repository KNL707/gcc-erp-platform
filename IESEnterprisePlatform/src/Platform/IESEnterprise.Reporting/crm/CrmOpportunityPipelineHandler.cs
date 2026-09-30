using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Crm;

/// <summary>
/// Opportunity pipeline — scoped strictly to effectiveBusinessUnitIds (rule 5.51).
/// PK column is OpportunityId (not Id).
/// </summary>
public sealed class CrmOpportunityPipelineHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "crm.opportunity-pipeline";

    private const int MaxPageSize = 10_000;

    private static readonly string[] AllowedStatuses =
    [
        "Prospecting", "Qualification", "Proposal", "Negotiation", "ClosedWon", "ClosedLost"
    ];

    private static readonly Dictionary<string, string> SortMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Title"] = "o.Title",
        ["Status"] = "o.Status",
        ["EstimatedValue"] = "o.EstimatedValue",
        ["ExpectedCloseDate"] = "o.ExpectedCloseDate",
        ["CreatedAt"] = "o.CreatedAt",
        ["ClosedAt"] = "o.ClosedAt",
    };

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

        var where = new List<string> { "o.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"o.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (request.Filters.TryGetValue("Status", out var status) && !string.IsNullOrWhiteSpace(status))
        {
            if (!AllowedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Invalid Status filter '{status}'.");
            where.Add("o.Status = @Status");
            parameters.Add(new SqlParameter("@Status", status));
        }

        if (TryDate(request.Filters, "FromDate", out var from))
        {
            where.Add("o.CreatedAt >= @From");
            parameters.Add(new SqlParameter("@From", from));
        }
        if (TryDate(request.Filters, "ToDate", out var to))
        {
            where.Add("o.CreatedAt < @To");
            parameters.Add(new SqlParameter("@To", to.AddDays(1)));
        }

        var whereSql = string.Join(" AND ", where);
        var orderBy = request.SortBy is not null && SortMap.TryGetValue(request.SortBy, out var col)
            ? $"{col} {(request.Desc ? "DESC" : "ASC")}, o.OpportunityId"
            : "o.CreatedAt DESC, o.OpportunityId";

        var pageSql = $"""
            SELECT o.OpportunityId,
                   o.Title,
                   o.Status,
                   o.EstimatedValue,
                   o.Currency,
                   o.AssignedToUserName,
                   o.ExpectedCloseDate,
                   o.CreatedAt,
                   o.ClosedAt
            FROM crm.Opportunities o
            WHERE {whereSql}
            ORDER BY {orderBy}
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*),
                   COALESCE(SUM(o.EstimatedValue), 0),
                   SUM(CASE WHEN o.Status = N'ClosedWon' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN o.Status = N'ClosedLost' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN o.Status NOT IN (N'ClosedWon', N'ClosedLost') THEN 1 ELSE 0 END)
            FROM crm.Opportunities o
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

        int total, won, lost, open;
        decimal pipelineValue;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            pipelineValue = r.GetDecimal(1);
            won = r.IsDBNull(2) ? 0 : r.GetInt32(2);
            lost = r.IsDBNull(3) ? 0 : r.GetInt32(3);
            open = r.IsDBNull(4) ? 0 : r.GetInt32(4);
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
                    ["OpportunityId"] = r.GetGuid(0),
                    ["Title"] = r.IsDBNull(1) ? "" : r.GetString(1),
                    ["Status"] = r.IsDBNull(2) ? "" : r.GetString(2),
                    ["EstimatedValue"] = r.IsDBNull(3) ? null : r.GetDecimal(3),
                    ["Currency"] = r.IsDBNull(4) ? "" : r.GetString(4),
                    ["AssignedTo"] = r.IsDBNull(5) ? "" : r.GetString(5),
                    ["ExpectedCloseDate"] = r.IsDBNull(6) ? null : r.GetValue(6),
                    ["CreatedAt"] = r.GetValue(7),
                    ["ClosedAt"] = r.IsDBNull(8) ? null : r.GetValue(8),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["PipelineValue"] = pipelineValue,
                ["OpenCount"] = open,
                ["WonCount"] = won,
                ["LostCount"] = lost,
                ["WinRate"] = (won + lost) == 0 ? 0m : Math.Round(100m * won / (won + lost), 1),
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
            ["PipelineValue"] = 0m,
            ["OpenCount"] = 0m,
            ["WonCount"] = 0m,
            ["LostCount"] = 0m,
            ["WinRate"] = 0m,
        }, DateTimeOffset.UtcNow);
}
