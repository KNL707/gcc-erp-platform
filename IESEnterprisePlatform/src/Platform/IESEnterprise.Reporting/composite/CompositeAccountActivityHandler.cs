using System.Globalization;
using System.Text;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Reporting.Abstractions;
using Microsoft.Data.SqlClient;

namespace IESEnterprise.Reporting.Composite;

/// <summary>
/// Account 360 activity timeline.
/// Most CRM work is logged against Lead / Contact / Opportunity — not Account.
/// When an Account is selected we expand to that account plus its contacts,
/// leads, and opportunities, then load matching activities (in-process).
/// Without an account filter we show activities whose related entity is Account
/// OR any Lead/Contact/Opportunity that has an AccountId (account-linked work).
/// </summary>
public sealed class CompositeAccountActivityHandler(
    ITenantContext tenant,
    ITenantConnectionResolver connections) : IReportHandler
{
    public string Key => "composite.account-activity";

    private const int MaxPageSize = 10_000;

    private static readonly string[] AllowedTypes =
        ["Task", "Call", "Meeting", "Note", "Email", "WhatsAppMessage"];

    private sealed class RelatedKey
    {
        public string Type = "";
        public Guid Id;
        public Guid? AccountId;
        public string AccountName = "";
        public string RelatedLabel = "";
    }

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

        Guid? filterAccountId = null;
        if (filters.TryGetValue("AccountId", out var accountRaw)
            && !string.IsNullOrWhiteSpace(accountRaw)
            && Guid.TryParse(accountRaw, out var aid)
            && aid != Guid.Empty)
        {
            filterAccountId = aid;
        }

        // 1) Build related-entity set from CRM (Account + Contacts + Leads + Opps)
        var related = await LoadRelatedEntitiesAsync(
            tenantId, effectiveBusinessUnitIds, filterAccountId, cancellationToken);

        if (related.Count == 0)
            return Empty();

        // 2) Query activities matching those related keys
        var where = new List<string>
        {
            "a.TenantId = @TenantId",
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

        // (RelatedEntityType, RelatedEntityId) IN (...)
        var orParts = new List<string>();
        var iRel = 0;
        foreach (var g in related.GroupBy(r => r.Type))
        {
            var typeParam = $"@rt{iRel}";
            parameters.Add(new SqlParameter(typeParam, g.Key));
            var idParams = new List<string>();
            var j = 0;
            foreach (var r in g)
            {
                var p = $"@rid{iRel}_{j}";
                idParams.Add(p);
                parameters.Add(new SqlParameter(p, r.Id));
                j++;
            }
            orParts.Add($"(a.RelatedEntityType = {typeParam} AND a.RelatedEntityId IN ({string.Join(",", idParams)}))");
            iRel++;
        }
        where.Add($"({string.Join(" OR ", orParts)})");

        if (filters.TryGetValue("Type", out var type) && !string.IsNullOrWhiteSpace(type))
        {
            if (!AllowedTypes.Contains(type, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Invalid Type '{type}'.");
            where.Add("a.Type = @Type");
            parameters.Add(new SqlParameter("@Type", type));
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
            SELECT a.Type,
                   a.Status,
                   a.Subject,
                   a.RelatedEntityType,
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
                   SUM(CASE WHEN a.Type = N'Task' AND a.Status = N'Open' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN a.Status = N'Completed' THEN 1 ELSE 0 END)
            FROM activitylog.Activities a
            WHERE {whereSql};
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "activitylog");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(cancellationToken);
        await SetTenant(conn, tenantId, cancellationToken);

        int total, openTasks, completed;
        await using (var cmd = new SqlCommand(totalsSql, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(cancellationToken);
            await r.ReadAsync(cancellationToken);
            total = r.GetInt32(0);
            openTasks = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
            completed = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2));
        }

        var relatedLookup = related.ToDictionary(
            x => (x.Type, x.Id),
            x => x,
            new RelKeyComparer());

        var raw = new List<(string Type, string Status, string Subject, string RelType, Guid? RelId, Guid? AssigneeId, object? DueAt, object? OccurredAt, object? CreatedAt)>();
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
                    r.IsDBNull(5) ? null : r.GetGuid(5),
                    r.IsDBNull(6) ? null : r.GetValue(6),
                    r.IsDBNull(7) ? null : r.GetValue(7),
                    r.IsDBNull(8) ? null : r.GetValue(8)));
            }
        }

        var userNames = await LoadUserNamesAsync(
            tenantId,
            raw.Where(x => x.AssigneeId is not null).Select(x => x.AssigneeId!.Value).Distinct().ToList(),
            cancellationToken);

        var distinctAccounts = new HashSet<Guid>();
        var rows = new List<IReadOnlyDictionary<string, object?>>();
        foreach (var x in raw)
        {
            var accountName = "";
            var relatedLabel = x.RelType;
            if (x.RelId is { } rid && relatedLookup.TryGetValue((x.RelType, rid), out var meta))
            {
                accountName = meta.AccountName;
                relatedLabel = string.IsNullOrWhiteSpace(meta.RelatedLabel)
                    ? $"{x.RelType}"
                    : $"{x.RelType}: {meta.RelatedLabel}";
                if (meta.AccountId is { } acc)
                    distinctAccounts.Add(acc);
            }

            rows.Add(new Dictionary<string, object?>
            {
                ["Type"] = x.Type,
                ["Status"] = x.Status,
                ["Subject"] = string.IsNullOrWhiteSpace(x.Subject) ? relatedLabel : x.Subject,
                ["AccountName"] = accountName,
                ["AssigneeName"] = x.AssigneeId is null
                    ? ""
                    : userNames.GetValueOrDefault(x.AssigneeId.Value, "Unknown user"),
                ["DueAt"] = x.DueAt,
                ["OccurredAt"] = x.OccurredAt,
                ["CreatedAt"] = x.CreatedAt,
            });
        }

        return new ReportResult(
            Rows: rows,
            TotalCount: total,
            Totals: new Dictionary<string, decimal>
            {
                ["Activities"] = total,
                ["Accounts"] = filterAccountId.HasValue ? 1 : distinctAccounts.Count,
                ["OpenTasks"] = openTasks,
                ["Completed"] = completed,
            },
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    private async Task<List<RelatedKey>> LoadRelatedEntitiesAsync(
        Guid tenantId,
        IReadOnlyList<Guid> buIds,
        Guid? filterAccountId,
        CancellationToken ct)
    {
        var result = new List<RelatedKey>();
        var connString = connections.Resolve(tenant.CurrentTenantSlug, "crm");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(ct);
        await SetTenant(conn, tenantId, ct);

        var buParams = new List<string>();
        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };
        for (var i = 0; i < buIds.Count; i++)
        {
            buParams.Add($"@bu{i}");
            parameters.Add(new SqlParameter($"@bu{i}", buIds[i]));
        }
        var buSql = string.Join(",", buParams);

        if (filterAccountId is { } accountId)
        {
            parameters.Add(new SqlParameter("@AccountId", accountId));

            // Account itself
            await using (var cmd = new SqlCommand($"""
                SELECT a.AccountId, a.Name
                FROM crm.Accounts a
                WHERE a.TenantId = @TenantId
                  AND a.AccountId = @AccountId
                  AND a.BusinessUnitId IN ({buSql});
                """, conn))
            {
                cmd.Parameters.AddRange(Clone(parameters));
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct))
                {
                    var id = r.GetGuid(0);
                    var name = r.IsDBNull(1) ? "Account" : r.GetString(1);
                    result.Add(new RelatedKey
                    {
                        Type = "Account",
                        Id = id,
                        AccountId = id,
                        AccountName = name,
                        RelatedLabel = name,
                    });
                }
            }

            // Contacts of account
            await using (var cmd = new SqlCommand($"""
                SELECT c.ContactId, a.AccountId, a.Name,
                       COALESCE(NULLIF(LTRIM(RTRIM(CONCAT(c.FirstName, N' ', c.LastName))), N''), c.Email, N'Contact')
                FROM crm.Contacts c
                INNER JOIN crm.Accounts a ON a.AccountId = c.AccountId AND a.TenantId = c.TenantId
                WHERE c.TenantId = @TenantId
                  AND c.AccountId = @AccountId
                  AND a.BusinessUnitId IN ({buSql});
                """, conn))
            {
                cmd.Parameters.AddRange(Clone(parameters));
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct))
                {
                    result.Add(new RelatedKey
                    {
                        Type = "Contact",
                        Id = r.GetGuid(0),
                        AccountId = r.GetGuid(1),
                        AccountName = r.IsDBNull(2) ? "" : r.GetString(2),
                        RelatedLabel = r.IsDBNull(3) ? "Contact" : r.GetString(3),
                    });
                }
            }

            // Leads linked to account
            await using (var cmd = new SqlCommand($"""
                SELECT l.LeadId, l.AccountId, a.Name,
                       COALESCE(
                         NULLIF(LTRIM(RTRIM(CONCAT(l.FirstName, N' ', l.LastName))), N''),
                         NULLIF(LTRIM(RTRIM(l.Company)), N''),
                         NULLIF(LTRIM(RTRIM(l.Description)), N''),
                         N'Lead')
                FROM crm.Leads l
                LEFT JOIN crm.Accounts a ON a.AccountId = l.AccountId AND a.TenantId = l.TenantId
                WHERE l.TenantId = @TenantId
                  AND l.AccountId = @AccountId
                  AND l.BusinessUnitId IN ({buSql});
                """, conn))
            {
                cmd.Parameters.AddRange(Clone(parameters));
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct))
                {
                    result.Add(new RelatedKey
                    {
                        Type = "Lead",
                        Id = r.GetGuid(0),
                        AccountId = r.IsDBNull(1) ? null : r.GetGuid(1),
                        AccountName = r.IsDBNull(2) ? "" : r.GetString(2),
                        RelatedLabel = r.IsDBNull(3) ? "Lead" : r.GetString(3),
                    });
                }
            }

            // Opportunities linked to account
            await using (var cmd = new SqlCommand($"""
                SELECT o.OpportunityId, o.AccountId, a.Name,
                       COALESCE(NULLIF(LTRIM(RTRIM(o.Title)), N''), N'Opportunity')
                FROM crm.Opportunities o
                LEFT JOIN crm.Accounts a ON a.AccountId = o.AccountId AND a.TenantId = o.TenantId
                WHERE o.TenantId = @TenantId
                  AND o.AccountId = @AccountId
                  AND o.BusinessUnitId IN ({buSql});
                """, conn))
            {
                cmd.Parameters.AddRange(Clone(parameters));
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct))
                {
                    result.Add(new RelatedKey
                    {
                        Type = "Opportunity",
                        Id = r.GetGuid(0),
                        AccountId = r.IsDBNull(1) ? null : r.GetGuid(1),
                        AccountName = r.IsDBNull(2) ? "" : r.GetString(2),
                        RelatedLabel = r.IsDBNull(3) ? "Opportunity" : r.GetString(3),
                    });
                }
            }

            return result;
        }

        // No account filter — all account-linked entities in BU scope
        await using (var cmd = new SqlCommand($"""
            SELECT a.AccountId, a.Name
            FROM crm.Accounts a
            WHERE a.TenantId = @TenantId AND a.BusinessUnitId IN ({buSql});
            """, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                var id = r.GetGuid(0);
                var name = r.IsDBNull(1) ? "Account" : r.GetString(1);
                result.Add(new RelatedKey
                {
                    Type = "Account", Id = id, AccountId = id,
                    AccountName = name, RelatedLabel = name,
                });
            }
        }

        await using (var cmd = new SqlCommand($"""
            SELECT c.ContactId, a.AccountId, a.Name,
                   COALESCE(NULLIF(LTRIM(RTRIM(CONCAT(c.FirstName, N' ', c.LastName))), N''), c.Email, N'Contact')
            FROM crm.Contacts c
            INNER JOIN crm.Accounts a ON a.AccountId = c.AccountId AND a.TenantId = c.TenantId
            WHERE c.TenantId = @TenantId AND a.BusinessUnitId IN ({buSql});
            """, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                result.Add(new RelatedKey
                {
                    Type = "Contact",
                    Id = r.GetGuid(0),
                    AccountId = r.GetGuid(1),
                    AccountName = r.IsDBNull(2) ? "" : r.GetString(2),
                    RelatedLabel = r.IsDBNull(3) ? "Contact" : r.GetString(3),
                });
            }
        }

        await using (var cmd = new SqlCommand($"""
            SELECT l.LeadId, l.AccountId, a.Name,
                   COALESCE(
                     NULLIF(LTRIM(RTRIM(CONCAT(l.FirstName, N' ', l.LastName))), N''),
                     NULLIF(LTRIM(RTRIM(l.Company)), N''),
                     NULLIF(LTRIM(RTRIM(l.Description)), N''),
                     N'Lead')
            FROM crm.Leads l
            INNER JOIN crm.Accounts a ON a.AccountId = l.AccountId AND a.TenantId = l.TenantId
            WHERE l.TenantId = @TenantId
              AND l.AccountId IS NOT NULL
              AND l.BusinessUnitId IN ({buSql});
            """, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                result.Add(new RelatedKey
                {
                    Type = "Lead",
                    Id = r.GetGuid(0),
                    AccountId = r.IsDBNull(1) ? null : r.GetGuid(1),
                    AccountName = r.IsDBNull(2) ? "" : r.GetString(2),
                    RelatedLabel = r.IsDBNull(3) ? "Lead" : r.GetString(3),
                });
            }
        }

        await using (var cmd = new SqlCommand($"""
            SELECT o.OpportunityId, o.AccountId, a.Name,
                   COALESCE(NULLIF(LTRIM(RTRIM(o.Title)), N''), N'Opportunity')
            FROM crm.Opportunities o
            INNER JOIN crm.Accounts a ON a.AccountId = o.AccountId AND a.TenantId = o.TenantId
            WHERE o.TenantId = @TenantId
              AND o.AccountId IS NOT NULL
              AND o.BusinessUnitId IN ({buSql});
            """, conn))
        {
            cmd.Parameters.AddRange(Clone(parameters));
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                result.Add(new RelatedKey
                {
                    Type = "Opportunity",
                    Id = r.GetGuid(0),
                    AccountId = r.IsDBNull(1) ? null : r.GetGuid(1),
                    AccountName = r.IsDBNull(2) ? "" : r.GetString(2),
                    RelatedLabel = r.IsDBNull(3) ? "Opportunity" : r.GetString(3),
                });
            }
        }

        return result;
    }

    private async Task<Dictionary<Guid, string>> LoadUserNamesAsync(
        Guid tenantId, List<Guid> ids, CancellationToken ct)
    {
        var map = new Dictionary<Guid, string>();
        if (ids.Count == 0) return map;

        var parameters = new List<SqlParameter> { new("@TenantId", tenantId) };
        var list = new List<string>();
        for (var i = 0; i < ids.Count; i++)
        {
            list.Add($"@u{i}");
            parameters.Add(new SqlParameter($"@u{i}", ids[i]));
        }

        var sql = $"""
            SELECT u.UserId,
                   COALESCE(NULLIF(LTRIM(RTRIM(u.FullName)), N''), u.Email, N'Unknown user')
            FROM security.Users u
            WHERE u.TenantId = @TenantId AND u.UserId IN ({string.Join(",", list)});
            """;

        var connString = connections.Resolve(tenant.CurrentTenantSlug, "security");
        await using var conn = new SqlConnection(connString);
        await conn.OpenAsync(ct);
        await SetTenant(conn, tenantId, ct);

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddRange(Clone(parameters));
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            map[r.GetGuid(0)] = r.IsDBNull(1) ? "Unknown user" : r.GetString(1);

        return map;
    }

    private sealed class RelKeyComparer : IEqualityComparer<(string Type, Guid Id)>
    {
        public bool Equals((string Type, Guid Id) x, (string Type, Guid Id) y) =>
            string.Equals(x.Type, y.Type, StringComparison.OrdinalIgnoreCase) && x.Id == y.Id;

        public int GetHashCode((string Type, Guid Id) obj) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Type), obj.Id);
    }

    private static async Task SetTenant(SqlConnection conn, Guid tenantId, CancellationToken ct)
    {
        await using var ctx = new SqlCommand(
            "EXEC sp_set_session_context @key = N'TenantId', @value = @v, @read_only = 1;", conn);
        ctx.Parameters.Add(new SqlParameter("@v", tenantId));
        await ctx.ExecuteNonQueryAsync(ct);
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
