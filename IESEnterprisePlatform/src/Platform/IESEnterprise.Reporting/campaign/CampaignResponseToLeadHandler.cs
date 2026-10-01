using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Campaign;

/// <summary>
/// CampaignResponses with conversion signal flag.
/// Interested + RequestedDemo = lead-generating signals (CRM consumer path).
/// BU-scoped. Campaign name resolved from SingleSend or Workflow tables.
/// </summary>
public sealed class CampaignResponseToLeadHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "campaign.response-to-lead";

    private const int MaxPageSize = 10_000;

    private static readonly string[] AllowedTypes =
        ["Interested", "NotInterested", "RequestedDemo", "Unsubscribed"];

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

        var where = new List<string> { "r.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"r.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (request.Filters.TryGetValue("ResponseType", out var rt) && !string.IsNullOrWhiteSpace(rt))
        {
            if (!AllowedTypes.Contains(rt, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Invalid ResponseType '{rt}'.");
            where.Add("r.ResponseType = @ResponseType");
            parameters.Add(new SqlParameter("@ResponseType", rt));
        }

        if (request.Filters.TryGetValue("LeadSignalsOnly", out var leadOnly)
            && leadOnly.Equals("Yes", StringComparison.OrdinalIgnoreCase))
        {
            where.Add("r.ResponseType IN (N'Interested', N'RequestedDemo')");
        }

        if (TryDate(request.Filters, "FromDate", out var from))
        {
            where.Add("r.RecordedAt >= @From");
            parameters.Add(new SqlParameter("@From", from));
        }
        if (TryDate(request.Filters, "ToDate", out var to))
        {
            where.Add("r.RecordedAt < @To");
            parameters.Add(new SqlParameter("@To", to.AddDays(1)));
        }

        var whereSql = string.Join(" AND ", where);

        var pageSql = $"""
            SELECT COALESCE(ss.Name, wf.Name, N'(unknown)') AS CampaignName,
                   r.ResponseType,
                   r.ContactId,
                   r.Notes,
                   r.RecordedAt,
                   CASE WHEN r.ResponseType IN (N'Interested', N'RequestedDemo')
                        THEN N'Yes' ELSE N'No' END AS ConversionSignal
            FROM marketing.CampaignResponses r
            LEFT JOIN marketing.SingleSendCampaigns ss ON ss.Id = r.CampaignId
            LEFT JOIN marketing.WorkflowCampaigns wf ON wf.Id = r.CampaignId
            WHERE {whereSql}
            ORDER BY r.RecordedAt DESC, r.Id
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*),
                   SUM(CASE WHEN r.ResponseType = N'Interested' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN r.ResponseType = N'RequestedDemo' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN r.ResponseType = N'NotInterested' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN r.ResponseType = N'Unsubscribed' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN r.ResponseType IN (N'Interested', N'RequestedDemo') THEN 1 ELSE 0 END)
            FROM marketing.CampaignResponses r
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

        int total, interested, demo, notInterested, unsub, signals;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            interested = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
            demo = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
            notInterested = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3));
            unsub = r.IsDBNull(4) ? 0 : Convert.ToInt32(r.GetValue(4));
            signals = r.IsDBNull(5) ? 0 : Convert.ToInt32(r.GetValue(5));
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
                    ["CampaignName"] = r.IsDBNull(0) ? "" : r.GetString(0),
                    ["ResponseType"] = r.IsDBNull(1) ? "" : r.GetString(1),
                    ["ContactId"] = r.IsDBNull(2) ? null : r.GetGuid(2),
                    ["Notes"] = r.IsDBNull(3) ? "" : r.GetString(3),
                    ["RecordedAt"] = r.GetValue(4),
                    ["ConversionSignal"] = r.IsDBNull(5) ? "No" : r.GetString(5),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["Responses"] = total,
                ["Interested"] = interested,
                ["RequestedDemo"] = demo,
                ["NotInterested"] = notInterested,
                ["Unsubscribed"] = unsub,
                ["LeadSignals"] = signals,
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
            ["Responses"] = 0m,
            ["Interested"] = 0m,
            ["RequestedDemo"] = 0m,
            ["NotInterested"] = 0m,
            ["Unsubscribed"] = 0m,
            ["LeadSignals"] = 0m,
        }, DateTimeOffset.UtcNow);
}
