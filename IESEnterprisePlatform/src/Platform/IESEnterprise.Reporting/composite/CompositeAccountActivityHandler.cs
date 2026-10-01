using System.Globalization;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Composite;

/// <summary>
/// Activities linked to Accounts (RelatedEntityType = Account).
/// Optional AccountId filter for single-account 360 timeline.
/// Stays inside activitylog — plan rule: no cross-context joins.
/// </summary>
public sealed class CompositeAccountActivityHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "composite.account-activity";

    private const int MaxPageSize = 10_000;

    private static readonly string[] AllowedTypes =
        ["Task", "Call", "Meeting", "Note", "Email", "WhatsAppMessage"];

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
            "a.TenantId = @TenantId",
            "a.RelatedEntityType = N'Account'",
            "a.IsDeleted = 0"
        };
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };

        var buParams = new List<string>();
        for (var i = 0; i < effectiveBusinessUnitIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", effectiveBusinessUnitIds[i]));
        }
        where.Add($"a.BusinessUnitId IN ({string.Join(",", buParams)})");

        if (request.Filters.TryGetValue("AccountId", out var accountRaw)
            && Guid.TryParse(accountRaw, out var accountId)
            && accountId != Guid.Empty)
        {
            where.Add("a.RelatedEntityId = @AccountId");
            parameters.Add(new SqlParameter("@AccountId", accountId));
        }

        if (request.Filters.TryGetValue("Type", out var type) && !string.IsNullOrWhiteSpace(type))
        {
            if (!AllowedTypes.Contains(type, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Invalid Type '{type}'.");
            where.Add("a.Type = @Type");
            parameters.Add(new SqlParameter("@Type", type));
        }

        if (TryDate(request.Filters, "FromDate", out var from))
        {
            where.Add("a.CreatedAt >= @From");
            parameters.Add(new SqlParameter("@From", from));
        }
        if (TryDate(request.Filters, "ToDate", out var to))
        {
            where.Add("a.CreatedAt < @To");
            parameters.Add(new SqlParameter("@To", to.AddDays(1)));
        }

        var whereSql = string.Join(" AND ", where);

        var pageSql = $"""
            SELECT a.Type,
                   a.Status,
                   a.Subject,
                   a.RelatedEntityId,
                   a.AssignedToUserId,
                   a.DueAt,
                   a.OccurredAt,
                   a.CreatedAt
            FROM activitylog.Activities a
            WHERE {whereSql}
            ORDER BY a.CreatedAt DESC
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var totalsSql = $"""
            SELECT COUNT(*),
                   COUNT(DISTINCT a.RelatedEntityId),
                   SUM(CASE WHEN a.Type = N'Task' AND a.Status = N'Open' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN a.Status = N'Completed' THEN 1 ELSE 0 END)
            FROM activitylog.Activities a
            WHERE {whereSql};
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "activitylog");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(cancellationToken);

        await using (var ctx = new SqlCommand(
            "EXEC sp_set_session_context @key = N'TenantId', @value = @v, @read_only = 1;", conn))
        {
            ctx.Parameters.Add(new SqlParameter("@v", tenantId));
            await ctx.ExecuteNonQueryAsync(cancellationToken);
        }

        int total, accounts, openTasks, completed;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            accounts = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
            openTasks = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
            completed = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3));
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
                    ["Type"] = r.IsDBNull(0) ? "" : r.GetString(0),
                    ["Status"] = r.IsDBNull(1) ? "" : r.GetString(1),
                    ["Subject"] = r.IsDBNull(2) ? "" : r.GetString(2),
                    ["RelatedEntityId"] = r.IsDBNull(3) ? null : r.GetGuid(3),
                    ["AssignedToUserId"] = r.IsDBNull(4) ? null : r.GetGuid(4),
                    ["DueAt"] = r.IsDBNull(5) ? null : r.GetValue(5),
                    ["OccurredAt"] = r.IsDBNull(6) ? null : r.GetValue(6),
                    ["CreatedAt"] = r.GetValue(7),
                });
            }
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["Activities"] = total,
                ["Accounts"] = accounts,
                ["OpenTasks"] = openTasks,
                ["Completed"] = completed,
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
            ["Activities"] = 0m,
            ["Accounts"] = 0m,
            ["OpenTasks"] = 0m,
            ["Completed"] = 0m,
        }, DateTimeOffset.UtcNow);
}
