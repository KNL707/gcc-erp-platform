using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Campaign;

/// <summary>
/// Single-send campaign performance roll-up.
/// Scoped strictly to effectiveBusinessUnitIds (rule 5.51).
/// Metrics mirror GetCampaignPerformanceHandler conventions:
/// engagement base = sent - bounced.
/// CAM-BUDGET-4 — also surfaces Committed/Actual spend and utilization %.
/// </summary>
public sealed class CampaignPerformanceHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "campaign.performance";

    private const int MaxPageSize = 10_000;

    private static readonly string[] AllowedStatuses = ["Draft", "Scheduled", "Sent", "Completed"];
    private static readonly string[] AllowedChannels = ["Email", "WhatsApp"];

    private static readonly Dictionary<string, string> SortMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Name"] = "c.Name",
        ["Status"] = "c.Status",
        ["Channel"] = "c.Channel",
        ["CreatedAt"] = "c.CreatedAt",
        ["Sent"] = "Sent",
        ["OpenRate"] = "OpenRate",
        ["ClickRate"] = "ClickRate",
        ["UtilizationPct"] = "UtilizationPct",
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

        var where = new List<string> { "c.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"c.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (request.Filters.TryGetValue("Status", out var status) && !string.IsNullOrWhiteSpace(status))
        {
            if (!AllowedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Invalid Status filter '{status}'.");
            where.Add("c.Status = @Status");
            parameters.Add(new SqlParameter("@Status", status));
        }

        if (request.Filters.TryGetValue("Channel", out var channel) && !string.IsNullOrWhiteSpace(channel))
        {
            if (!AllowedChannels.Contains(channel, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Invalid Channel filter '{channel}'.");
            where.Add("c.Channel = @Channel");
            parameters.Add(new SqlParameter("@Channel", channel));
        }

        if (TryDate(request.Filters, "FromDate", out var from))
        {
            where.Add("c.CreatedAt >= @From");
            parameters.Add(new SqlParameter("@From", from));
        }
        if (TryDate(request.Filters, "ToDate", out var to))
        {
            where.Add("c.CreatedAt < @To");
            parameters.Add(new SqlParameter("@To", to.AddDays(1)));
        }

        var whereSql = string.Join(" AND ", where);

        var orderBy = request.SortBy is not null && SortMap.TryGetValue(request.SortBy, out var col)
            ? $"{col} {(request.Desc ? "DESC" : "ASC")}, c.Id"
            : "c.CreatedAt DESC, c.Id";

        var spendJoin = """
            LEFT JOIN (
                SELECT CampaignId,
                       SUM(CASE WHEN Type = N'Committed' AND IsDeleted = 0 THEN Amount ELSE 0 END) AS CommittedAmount,
                       SUM(CASE WHEN Type = N'Actual' AND IsDeleted = 0 THEN Amount ELSE 0 END) AS ActualAmount
                FROM marketing.CampaignSpendItems
                WHERE TenantId = @TenantId
                GROUP BY CampaignId
            ) sp ON sp.CampaignId = c.Id
            """;

        var pageSql = $"""
            SELECT c.Id,
                   c.Name,
                   c.Status,
                   c.Channel,
                   CASE WHEN c.IsAbTest = 1 THEN N'Yes' ELSE N'No' END AS IsAbTest,
                   COALESCE(m.Sent, 0) AS Sent,
                   COALESCE(m.Delivered, 0) AS Delivered,
                   COALESCE(m.Opened, 0) AS Opened,
                   COALESCE(m.Clicked, 0) AS Clicked,
                   COALESCE(m.Bounced, 0) AS Bounced,
                   COALESCE(m.Failed, 0) AS Failed,
                   CASE
                       WHEN COALESCE(m.Sent, 0) - COALESCE(m.Bounced, 0) <= 0 THEN 0
                       ELSE ROUND(100.0 * COALESCE(m.Opened, 0)
                            / (COALESCE(m.Sent, 0) - COALESCE(m.Bounced, 0)), 1)
                   END AS OpenRate,
                   CASE
                       WHEN COALESCE(m.Sent, 0) - COALESCE(m.Bounced, 0) <= 0 THEN 0
                       ELSE ROUND(100.0 * COALESCE(m.Clicked, 0)
                            / (COALESCE(m.Sent, 0) - COALESCE(m.Bounced, 0)), 1)
                   END AS ClickRate,
                   CASE
                       WHEN COALESCE(m.Sent, 0) = 0 THEN 0
                       ELSE ROUND(100.0 * COALESCE(m.Bounced, 0) / COALESCE(m.Sent, 0), 1)
                   END AS BounceRate,
                   c.BudgetAmount,
                   COALESCE(sp.CommittedAmount, 0) AS CommittedAmount,
                   COALESCE(sp.ActualAmount, 0) AS ActualAmount,
                   CASE
                       WHEN c.BudgetAmount IS NULL OR c.BudgetAmount = 0 THEN 0
                       ELSE ROUND(100.0 * (COALESCE(sp.CommittedAmount, 0) + COALESCE(sp.ActualAmount, 0))
                            / c.BudgetAmount, 1)
                   END AS UtilizationPct,
                   c.CreatedAt
            FROM marketing.SingleSendCampaigns c
            LEFT JOIN (
                SELECT a.CampaignId,
                       SUM(CASE WHEN a.Status = N'Sent' THEN 1 ELSE 0 END) AS Sent,
                       SUM(CASE WHEN a.DeliveredAt IS NOT NULL THEN 1 ELSE 0 END) AS Delivered,
                       SUM(CASE WHEN a.OpenedAt IS NOT NULL THEN 1 ELSE 0 END) AS Opened,
                       SUM(CASE WHEN a.ClickedAt IS NOT NULL THEN 1 ELSE 0 END) AS Clicked,
                       SUM(CASE WHEN a.BouncedAt IS NOT NULL THEN 1 ELSE 0 END) AS Bounced,
                       SUM(CASE WHEN a.Status = N'Failed' THEN 1 ELSE 0 END) AS Failed
                FROM marketing.CampaignSendAttempts a
                WHERE a.TenantId = @TenantId
                GROUP BY a.CampaignId
            ) m ON m.CampaignId = c.Id
            {spendJoin}
            WHERE {whereSql}
            ORDER BY {orderBy}
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*),
                   COALESCE(SUM(m.Sent), 0),
                   COALESCE(SUM(m.Opened), 0),
                   COALESCE(SUM(m.Clicked), 0),
                   COALESCE(SUM(m.Bounced), 0),
                   COALESCE(SUM(m.Failed), 0),
                   COALESCE(SUM(c.BudgetAmount), 0),
                   COALESCE(SUM(sp.CommittedAmount), 0),
                   COALESCE(SUM(sp.ActualAmount), 0)
            FROM marketing.SingleSendCampaigns c
            LEFT JOIN (
                SELECT a.CampaignId,
                       SUM(CASE WHEN a.Status = N'Sent' THEN 1 ELSE 0 END) AS Sent,
                       SUM(CASE WHEN a.OpenedAt IS NOT NULL THEN 1 ELSE 0 END) AS Opened,
                       SUM(CASE WHEN a.ClickedAt IS NOT NULL THEN 1 ELSE 0 END) AS Clicked,
                       SUM(CASE WHEN a.BouncedAt IS NOT NULL THEN 1 ELSE 0 END) AS Bounced,
                       SUM(CASE WHEN a.Status = N'Failed' THEN 1 ELSE 0 END) AS Failed
                FROM marketing.CampaignSendAttempts a
                WHERE a.TenantId = @TenantId
                GROUP BY a.CampaignId
            ) m ON m.CampaignId = c.Id
            {spendJoin}
            WHERE {whereSql};
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "marketing");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(cancellationToken);

        await using (var ctx = new SqlCommand(
            "EXEC sp_set_session_context @key = N'TenantId', @value = @v, @read_only = 1;", conn))
        {
            ctx.Parameters.Add(new SqlParameter("@v", tenantId));
            await ctx.ExecuteNonQueryAsync(cancellationToken);
        }

        int campaignCount, sentTotal, openedTotal, clickedTotal, bouncedTotal, failedTotal;
        decimal budgetTotal, committedTotal, actualTotal;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            campaignCount = r.GetInt32(0);
            sentTotal = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
            openedTotal = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
            clickedTotal = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3));
            bouncedTotal = r.IsDBNull(4) ? 0 : Convert.ToInt32(r.GetValue(4));
            failedTotal = r.IsDBNull(5) ? 0 : Convert.ToInt32(r.GetValue(5));
            budgetTotal = r.IsDBNull(6) ? 0m : r.GetDecimal(6);
            committedTotal = r.IsDBNull(7) ? 0m : r.GetDecimal(7);
            actualTotal = r.IsDBNull(8) ? 0m : r.GetDecimal(8);
        }

        var engagementBase = Math.Max(sentTotal - bouncedTotal, 0);
        static decimal Rate(int n, int d) => d == 0 ? 0m : Math.Round(100m * n / d, 1);
        var utilTotal = budgetTotal <= 0
            ? 0m
            : Math.Round(100m * (committedTotal + actualTotal) / budgetTotal, 1);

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
                    ["CampaignId"] = r.GetGuid(0),
                    ["Name"] = r.IsDBNull(1) ? "" : r.GetString(1),
                    ["Status"] = r.IsDBNull(2) ? "" : r.GetString(2),
                    ["Channel"] = r.IsDBNull(3) ? "" : r.GetString(3),
                    ["IsAbTest"] = r.IsDBNull(4) ? "No" : r.GetString(4),
                    ["Sent"] = r.IsDBNull(5) ? 0 : Convert.ToInt32(r.GetValue(5)),
                    ["Delivered"] = r.IsDBNull(6) ? 0 : Convert.ToInt32(r.GetValue(6)),
                    ["Opened"] = r.IsDBNull(7) ? 0 : Convert.ToInt32(r.GetValue(7)),
                    ["Clicked"] = r.IsDBNull(8) ? 0 : Convert.ToInt32(r.GetValue(8)),
                    ["Bounced"] = r.IsDBNull(9) ? 0 : Convert.ToInt32(r.GetValue(9)),
                    ["Failed"] = r.IsDBNull(10) ? 0 : Convert.ToInt32(r.GetValue(10)),
                    ["OpenRate"] = r.IsDBNull(11) ? 0m : Convert.ToDecimal(r.GetValue(11)),
                    ["ClickRate"] = r.IsDBNull(12) ? 0m : Convert.ToDecimal(r.GetValue(12)),
                    ["BounceRate"] = r.IsDBNull(13) ? 0m : Convert.ToDecimal(r.GetValue(13)),
                    ["BudgetAmount"] = r.IsDBNull(14) ? null : r.GetDecimal(14),
                    ["CommittedAmount"] = r.IsDBNull(15) ? 0m : r.GetDecimal(15),
                    ["ActualAmount"] = r.IsDBNull(16) ? 0m : r.GetDecimal(16),
                    ["UtilizationPct"] = r.IsDBNull(17) ? 0m : Convert.ToDecimal(r.GetValue(17)),
                    ["CreatedAt"] = r.GetValue(18),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: campaignCount,
            Totals: new Dictionary<string, decimal>
            {
                ["Campaigns"] = campaignCount,
                ["Sent"] = sentTotal,
                ["Opened"] = openedTotal,
                ["Clicked"] = clickedTotal,
                ["Failed"] = failedTotal,
                ["OpenRate"] = Rate(openedTotal, engagementBase),
                ["ClickRate"] = Rate(clickedTotal, engagementBase),
                ["BudgetAmount"] = budgetTotal,
                ["CommittedAmount"] = committedTotal,
                ["ActualAmount"] = actualTotal,
                ["UtilizationPct"] = utilTotal,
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
            ["Campaigns"] = 0m,
            ["Sent"] = 0m,
            ["Opened"] = 0m,
            ["Clicked"] = 0m,
            ["Failed"] = 0m,
            ["OpenRate"] = 0m,
            ["ClickRate"] = 0m,
            ["BudgetAmount"] = 0m,
            ["CommittedAmount"] = 0m,
            ["ActualAmount"] = 0m,
            ["UtilizationPct"] = 0m,
        }, DateTimeOffset.UtcNow);
}
