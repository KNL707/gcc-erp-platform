using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Campaign;

/// <summary>
/// Send attempt log with campaign name and contact display label (CRM).
/// </summary>
public sealed class CampaignSendAttemptLogHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "campaign.send-attempt-log";

    private const int MaxPageSize = 10_000;

    private static readonly string[] AllowedStatuses = ["Pending", "Sent", "Failed"];
    private static readonly string[] AllowedChannels = ["Email", "WhatsApp"];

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

        var where = new List<string> { "a.TenantId = @TenantId" };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"a.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (filters.TryGetValue("Status", out var status) && !string.IsNullOrWhiteSpace(status))
        {
            if (!AllowedStatuses.Contains(status, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Invalid Status '{status}'.");
            where.Add("a.Status = @Status");
            parameters.Add(new SqlParameter("@Status", status));
        }

        if (filters.TryGetValue("Channel", out var channel) && !string.IsNullOrWhiteSpace(channel))
        {
            if (!AllowedChannels.Contains(channel, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Invalid Channel '{channel}'.");
            where.Add("c.Channel = @Channel");
            parameters.Add(new SqlParameter("@Channel", channel));
        }

        if (TryDate(filters, "FromDate", out var from))
        {
            where.Add("a.CreatedAt >= @From");
            parameters.Add(new SqlParameter("@From", from));
        }
        if (TryDate(filters, "ToDate", out var to))
        {
            where.Add("a.CreatedAt < @To");
            parameters.Add(new SqlParameter("@To", to.AddDays(1)));
        }

        var whereSql = string.Join(" AND ", where);

        var pageSql = $"""
            SELECT COALESCE(c.Name, N'(unknown)') AS CampaignName,
                   COALESCE(c.Channel, N'') AS Channel,
                   a.Status,
                   a.VariantLabel,
                   a.ContactId,
                   a.SentAt,
                   a.DeliveredAt,
                   a.OpenedAt,
                   a.ClickedAt,
                   a.BouncedAt,
                   a.ErrorMessage
            FROM marketing.CampaignSendAttempts a
            LEFT JOIN marketing.SingleSendCampaigns c ON c.Id = a.CampaignId
            WHERE {whereSql}
            ORDER BY a.CreatedAt DESC, a.Id
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*),
                   SUM(CASE WHEN a.Status = N'Sent' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN a.Status = N'Failed' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN a.OpenedAt IS NOT NULL THEN 1 ELSE 0 END),
                   SUM(CASE WHEN a.ClickedAt IS NOT NULL THEN 1 ELSE 0 END),
                   SUM(CASE WHEN a.BouncedAt IS NOT NULL THEN 1 ELSE 0 END)
            FROM marketing.CampaignSendAttempts a
            LEFT JOIN marketing.SingleSendCampaigns c ON c.Id = a.CampaignId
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

        int total, sent, failed, opened, clicked, bounced;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            sent = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
            failed = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
            opened = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3));
            clicked = r.IsDBNull(4) ? 0 : Convert.ToInt32(r.GetValue(4));
            bounced = r.IsDBNull(5) ? 0 : Convert.ToInt32(r.GetValue(5));
        }

        var raw = new List<(string Campaign, string Channel, string Status, string Variant, Guid? ContactId, object? Sent, object? Del, object? Opened, object? Clicked, object? Bounced, string Error)>();
        await using (var cmd = new SqlCommand(pageSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            cmd.Parameters.Add(new SqlParameter("@Skip", (page - 1) * pageSize));
            cmd.Parameters.Add(new SqlParameter("@Take", pageSize));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await r.ReadAsync(cancellationToken))
            {
                raw.Add((
                    r.IsDBNull(0) ? "" : r.GetString(0),
                    r.IsDBNull(1) ? "" : r.GetString(1),
                    r.IsDBNull(2) ? "" : r.GetString(2),
                    r.IsDBNull(3) ? "" : r.GetString(3),
                    r.IsDBNull(4) ? null : r.GetGuid(4),
                    r.IsDBNull(5) ? null : r.GetValue(5),
                    r.IsDBNull(6) ? null : r.GetValue(6),
                    r.IsDBNull(7) ? null : r.GetValue(7),
                    r.IsDBNull(8) ? null : r.GetValue(8),
                    r.IsDBNull(9) ? null : r.GetValue(9),
                    r.IsDBNull(10) ? "" : r.GetString(10)));
            }
        }

        var contactLabels = await LoadContactLabelsAsync(
            tenantId,
            raw.Where(x => x.ContactId is not null).Select(x => x.ContactId!.Value).Distinct().ToList(),
            cancellationToken);

        var rows = raw.Select(x => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
        {
            ["CampaignName"] = x.Campaign,
            ["Channel"] = x.Channel,
            ["Status"] = x.Status,
            ["VariantLabel"] = x.Variant,
            ["ContactLabel"] = x.ContactId is null
                ? ""
                : contactLabels.GetValueOrDefault(x.ContactId.Value, "Contact"),
            ["SentAt"] = x.Sent,
            ["DeliveredAt"] = x.Del,
            ["OpenedAt"] = x.Opened,
            ["ClickedAt"] = x.Clicked,
            ["BouncedAt"] = x.Bounced,
            ["ErrorMessage"] = x.Error,
        }).ToList();

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["Attempts"] = total,
                ["Sent"] = sent,
                ["Failed"] = failed,
                ["Opened"] = opened,
                ["Clicked"] = clicked,
                ["Bounced"] = bounced,
            },
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    private async Task<Dictionary<Guid, string>> LoadContactLabelsAsync(
        Guid tenantId, List<Guid> contactIds, CancellationToken ct)
    {
        var map = new Dictionary<Guid, string>();
        if (contactIds.Count == 0) return map;

        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };
        var ids = new List<string>();
        for (var i = 0; i < contactIds.Count; i++)
        {
            ids.Add($"@c{i}");
            parameters.Add(new SqlParameter($"@c{i}", contactIds[i]));
        }

        var sql = $"""
            SELECT c.ContactId,
                   COALESCE(
                     NULLIF(LTRIM(RTRIM(CONCAT(c.FirstName, N' ', c.LastName))), N''),
                     NULLIF(LTRIM(RTRIM(c.Email)), N''),
                     N'Contact') AS Label
            FROM crm.Contacts c
            WHERE c.TenantId = @TenantId AND c.ContactId IN ({string.Join(",", ids)});
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "crm");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(ct);
        await using (var ctx = new SqlCommand(
            "EXEC sp_set_session_context @key = N'TenantId', @value = @v, @read_only = 1;", conn))
        {
            ctx.Parameters.Add(new SqlParameter("@v", tenantId));
            await ctx.ExecuteNonQueryAsync(ct);
        }

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddRange(Clone(parameters));
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            map[r.GetGuid(0)] = r.IsDBNull(1) ? "Contact" : r.GetString(1);

        return map;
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
            ["Attempts"] = 0m,
            ["Sent"] = 0m,
            ["Failed"] = 0m,
            ["Opened"] = 0m,
            ["Clicked"] = 0m,
            ["Bounced"] = 0m,
        }, DateTimeOffset.UtcNow);
}
