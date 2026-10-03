using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Campaign;

/// <summary>
/// CAM-BUDGET-4 — BU-scoped budget utilization across SingleSend and Workflow campaigns.
/// Spend: Committed + Actual only (Planned spend lines are forecasts).
/// </summary>
public sealed class CampaignBudgetUtilizationHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "campaign.budget-utilization";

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
        var filters = request.Filters ?? new Dictionary<string, string>();

        var kindFilter = filters.TryGetValue("Kind", out var k) && !string.IsNullOrWhiteSpace(k)
            ? k.Trim()
            : null;
        if (kindFilter is not null &&
            !string.Equals(kindFilter, "SingleSend", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(kindFilter, "Workflow", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"Invalid Kind filter '{kindFilter}'.");

        var softOnly = filters.TryGetValue("SoftOnly", out var so) &&
                       string.Equals(so, "Yes", StringComparison.OrdinalIgnoreCase);
        var hardOnly = filters.TryGetValue("HardOnly", out var ho) &&
                       string.Equals(ho, "Yes", StringComparison.OrdinalIgnoreCase);

        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };
        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        var buIn = string.Join(",", buParams);

        var dateClausesSs = new List<string>();
        var dateClausesWf = new List<string>();
        if (TryDate(filters, "FromDate", out var from))
        {
            dateClausesSs.Add("c.CreatedAt >= @From");
            dateClausesWf.Add("w.CreatedAt >= @From");
            parameters.Add(new SqlParameter("@From", from));
        }
        if (TryDate(filters, "ToDate", out var to))
        {
            dateClausesSs.Add("c.CreatedAt < @To");
            dateClausesWf.Add("w.CreatedAt < @To");
            parameters.Add(new SqlParameter("@To", to.AddDays(1)));
        }
        var extraSs = dateClausesSs.Count > 0 ? " AND " + string.Join(" AND ", dateClausesSs) : "";
        var extraWf = dateClausesWf.Count > 0 ? " AND " + string.Join(" AND ", dateClausesWf) : "";

        var includeSs = kindFilter is null ||
                        string.Equals(kindFilter, "SingleSend", StringComparison.OrdinalIgnoreCase);
        var includeWf = kindFilter is null ||
                        string.Equals(kindFilter, "Workflow", StringComparison.OrdinalIgnoreCase);

        var parts = new List<string>();
        if (includeSs)
        {
            parts.Add($"""
                SELECT N'SingleSend' AS Kind,
                       c.Id AS CampaignId,
                       c.Name,
                       c.Status,
                       c.BudgetCurrency AS Currency,
                       c.BudgetAmount AS PlannedAmount,
                       COALESCE(s.CommittedAmount, 0) AS CommittedAmount,
                       COALESCE(s.ActualAmount, 0) AS ActualAmount,
                       c.CreatedAt
                FROM marketing.SingleSendCampaigns c
                LEFT JOIN (
                    SELECT CampaignId,
                           SUM(CASE WHEN Type = N'Committed' AND IsDeleted = 0 THEN Amount ELSE 0 END) AS CommittedAmount,
                           SUM(CASE WHEN Type = N'Actual' AND IsDeleted = 0 THEN Amount ELSE 0 END) AS ActualAmount
                    FROM marketing.CampaignSpendItems
                    WHERE TenantId = @TenantId
                    GROUP BY CampaignId
                ) s ON s.CampaignId = c.Id
                WHERE c.TenantId = @TenantId
                  AND c.BusinessUnitId IN ({buIn})
                  {extraSs}
                """);
        }
        if (includeWf)
        {
            parts.Add($"""
                SELECT N'Workflow' AS Kind,
                       w.Id AS CampaignId,
                       w.Name,
                       w.Status,
                       w.BudgetCurrency AS Currency,
                       w.BudgetAmount AS PlannedAmount,
                       COALESCE(s.CommittedAmount, 0) AS CommittedAmount,
                       COALESCE(s.ActualAmount, 0) AS ActualAmount,
                       w.CreatedAt
                FROM marketing.WorkflowCampaigns w
                LEFT JOIN (
                    SELECT CampaignId,
                           SUM(CASE WHEN Type = N'Committed' AND IsDeleted = 0 THEN Amount ELSE 0 END) AS CommittedAmount,
                           SUM(CASE WHEN Type = N'Actual' AND IsDeleted = 0 THEN Amount ELSE 0 END) AS ActualAmount
                    FROM marketing.CampaignSpendItems
                    WHERE TenantId = @TenantId
                    GROUP BY CampaignId
                ) s ON s.CampaignId = w.Id
                WHERE w.TenantId = @TenantId
                  AND w.BusinessUnitId IN ({buIn})
                  {extraWf}
                """);
        }

        if (parts.Count == 0)
            return Empty();

        var unionSql = string.Join(" UNION ALL ", parts);

        var outerWhere = new List<string>();
        if (softOnly)
            outerWhere.Add("PlannedAmount IS NOT NULL AND PlannedAmount > 0 AND (CommittedAmount + ActualAmount) >= 0.8 * PlannedAmount");
        if (hardOnly)
            outerWhere.Add("PlannedAmount IS NOT NULL AND PlannedAmount > 0 AND (CommittedAmount + ActualAmount) >= PlannedAmount");
        var outerWhereSql = outerWhere.Count > 0 ? "WHERE " + string.Join(" AND ", outerWhere) : "";

        var baseCte = $"""
            WITH src AS (
                {unionSql}
            ),
            calc AS (
                SELECT Kind, CampaignId, Name, Status, Currency, PlannedAmount,
                       CommittedAmount, ActualAmount,
                       CASE WHEN PlannedAmount IS NULL THEN NULL
                            ELSE PlannedAmount - (CommittedAmount + ActualAmount) END AS RemainingAmount,
                       CASE WHEN PlannedAmount IS NULL OR PlannedAmount = 0 THEN 0
                            ELSE ROUND(100.0 * (CommittedAmount + ActualAmount) / PlannedAmount, 1) END AS UtilizationPct,
                       CreatedAt
                FROM src
            )
            """;

        var pageSql = $"""
            {baseCte}
            SELECT Kind, CampaignId, Name, Status, Currency, PlannedAmount,
                   CommittedAmount, ActualAmount, RemainingAmount, UtilizationPct, CreatedAt
            FROM calc
            {outerWhereSql}
            ORDER BY CreatedAt DESC, CampaignId
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            {baseCte}
            SELECT COUNT(*),
                   COALESCE(SUM(PlannedAmount), 0),
                   COALESCE(SUM(CommittedAmount), 0),
                   COALESCE(SUM(ActualAmount), 0),
                   COALESCE(SUM(CASE WHEN PlannedAmount IS NOT NULL THEN PlannedAmount - (CommittedAmount + ActualAmount) ELSE 0 END), 0)
            FROM calc
            {outerWhereSql};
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

        int totalCount;
        decimal plannedSum, committedSum, actualSum, remainingSum;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            totalCount = r.GetInt32(0);
            plannedSum = r.IsDBNull(1) ? 0m : r.GetDecimal(1);
            committedSum = r.IsDBNull(2) ? 0m : r.GetDecimal(2);
            actualSum = r.IsDBNull(3) ? 0m : r.GetDecimal(3);
            remainingSum = r.IsDBNull(4) ? 0m : r.GetDecimal(4);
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
                var planned = r.IsDBNull(5) ? (decimal?)null : r.GetDecimal(5);
                var committed = r.IsDBNull(6) ? 0m : r.GetDecimal(6);
                var actual = r.IsDBNull(7) ? 0m : r.GetDecimal(7);
                var remaining = r.IsDBNull(8) ? (decimal?)null : r.GetDecimal(8);
                var util = r.IsDBNull(9) ? 0m : Convert.ToDecimal(r.GetValue(9));
                var soft = planned is > 0 && util >= 80m;
                var hard = planned is > 0 && util >= 100m;

                rows.Add(new Dictionary<string, object?>
                {
                    ["Kind"] = r.IsDBNull(0) ? "" : r.GetString(0),
                    ["CampaignId"] = r.GetGuid(1),
                    ["Name"] = r.IsDBNull(2) ? "" : r.GetString(2),
                    ["Status"] = r.IsDBNull(3) ? "" : r.GetString(3),
                    ["Currency"] = r.IsDBNull(4) ? "" : r.GetString(4),
                    ["PlannedAmount"] = planned,
                    ["CommittedAmount"] = committed,
                    ["ActualAmount"] = actual,
                    ["RemainingAmount"] = remaining,
                    ["UtilizationPct"] = util,
                    ["SoftLimitExceeded"] = soft ? "Yes" : "No",
                    ["HardLimitExceeded"] = hard ? "Yes" : "No",
                    ["CreatedAt"] = r.GetValue(10),
                });
            }
        }

        var overallUtil = plannedSum <= 0
            ? 0m
            : Math.Round(100m * (committedSum + actualSum) / plannedSum, 1);

        return new ReportResult(
            Rows: rows,
            TotalCount: totalCount,
            Totals: new Dictionary<string, decimal>
            {
                ["Campaigns"] = totalCount,
                ["PlannedAmount"] = plannedSum,
                ["CommittedAmount"] = committedSum,
                ["ActualAmount"] = actualSum,
                ["RemainingAmount"] = remainingSum,
                ["UtilizationPct"] = overallUtil,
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
            ["PlannedAmount"] = 0m,
            ["CommittedAmount"] = 0m,
            ["ActualAmount"] = 0m,
            ["RemainingAmount"] = 0m,
            ["UtilizationPct"] = 0m,
        }, DateTimeOffset.UtcNow);
}
