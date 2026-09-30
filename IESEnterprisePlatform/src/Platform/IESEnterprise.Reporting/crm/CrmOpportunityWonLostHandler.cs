using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Crm;

/// <summary>
/// Closed opportunities only (ClosedWon / ClosedLost). BU-scoped.
/// </summary>
public sealed class CrmOpportunityWonLostHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "crm.opportunity-won-lost";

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

        var where = new List<string>
        {
            "o.TenantId = @TenantId",
            "o.Status IN (N'ClosedWon', N'ClosedLost')"
        };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"o.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (request.Filters.TryGetValue("Outcome", out var outcome) && !string.IsNullOrWhiteSpace(outcome))
        {
            if (outcome is not ("ClosedWon" or "ClosedLost"))
                throw new ArgumentException($"Invalid Outcome '{outcome}'.");
            where.Add("o.Status = @Outcome");
            parameters.Add(new SqlParameter("@Outcome", outcome));
        }

        if (TryDate(request.Filters, "FromDate", out var from))
        {
            where.Add("COALESCE(o.ClosedAt, o.CreatedAt) >= @From");
            parameters.Add(new SqlParameter("@From", from));
        }
        if (TryDate(request.Filters, "ToDate", out var to))
        {
            where.Add("COALESCE(o.ClosedAt, o.CreatedAt) < @To");
            parameters.Add(new SqlParameter("@To", to.AddDays(1)));
        }

        var whereSql = string.Join(" AND ", where);

        var pageSql = $"""
            SELECT o.OpportunityId,
                   o.Title,
                   o.Status,
                   o.EstimatedValue,
                   o.AssignedToUserName,
                   o.ExpectedCloseDate,
                   o.ClosedAt
            FROM crm.Opportunities o
            WHERE {whereSql}
            ORDER BY COALESCE(o.ClosedAt, o.CreatedAt) DESC, o.OpportunityId
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*),
                   SUM(CASE WHEN o.Status = N'ClosedWon' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN o.Status = N'ClosedLost' THEN 1 ELSE 0 END),
                   COALESCE(SUM(CASE WHEN o.Status = N'ClosedWon' THEN o.EstimatedValue ELSE 0 END), 0),
                   COALESCE(SUM(CASE WHEN o.Status = N'ClosedLost' THEN o.EstimatedValue ELSE 0 END), 0)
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

        int total, won, lost;
        decimal wonValue, lostValue;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            won = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
            lost = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
            wonValue = r.IsDBNull(3) ? 0m : Convert.ToDecimal(r.GetValue(3));
            lostValue = r.IsDBNull(4) ? 0m : Convert.ToDecimal(r.GetValue(4));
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
                    ["AssignedTo"] = r.IsDBNull(4) ? "" : r.GetString(4),
                    ["ExpectedCloseDate"] = r.IsDBNull(5) ? null : r.GetValue(5),
                    ["ClosedAt"] = r.IsDBNull(6) ? null : r.GetValue(6),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["Closed"] = total,
                ["WonCount"] = won,
                ["LostCount"] = lost,
                ["WonValue"] = wonValue,
                ["LostValue"] = lostValue,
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
            ["Closed"] = 0m,
            ["WonCount"] = 0m,
            ["LostCount"] = 0m,
            ["WonValue"] = 0m,
            ["LostValue"] = 0m,
            ["WinRate"] = 0m,
        }, DateTimeOffset.UtcNow);
}
