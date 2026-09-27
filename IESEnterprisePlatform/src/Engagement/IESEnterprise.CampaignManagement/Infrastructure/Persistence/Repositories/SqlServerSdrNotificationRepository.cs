using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Repositories;

// Every query in this file uses raw SQL (FromSqlInterpolated against the real
// DbSet for entities, Database.SqlQuery for plain scalar projections) rather
// than LINQ, per this codebase's own established rule (5.33/5.35): joins or
// filters across VO-mapped-ID entities (SdrNotification.Id, SdrNotificationRead
// .SdrNotificationId) have produced "Object must implement IConvertible"
// crashes four confirmed times elsewhere in this project. Given
// SdrNotificationRead's whole purpose is a join against SdrNotification by
// exactly that VO-mapped FK, defaulting straight to raw SQL here is the
// established, not speculative, choice.
internal sealed class SqlServerSdrNotificationRepository(MarketingDbContext db)
    : ISdrNotificationRepository
{
    public async Task<IReadOnlyList<SdrNotificationListItem>> ListForUserAsync(
        Guid tenantId, Guid businessUnitId, Guid userId, IReadOnlyList<string> userRoles,
        CancellationToken ct = default)
    {
        if (userRoles.Count == 0) return [];

        // 1. Candidate notifications for this tenant/BU — real entities via
        //    FromSqlInterpolated on the actual DbSet, so HasConversion on Id/
        //    TenantId etc. is respected (not the ad-hoc-model SqlQuery<T> path,
        //    which does NOT know about custom conversions — rule 5.33).
        //    TargetRoles IS NOT NULL excludes pre-feature rows, which are
        //    unroutable by design (no role information to match against).
        var candidates = await db.SdrNotifications
            .FromSqlInterpolated($"""
                SELECT * FROM marketing.SdrNotifications
                WHERE TenantId = {tenantId}
                  AND BusinessUnitId = {businessUnitId}
                  AND TargetRoles IS NOT NULL
                ORDER BY CreatedAt DESC
                """)
            .ToListAsync(ct);

        if (candidates.Count == 0) return [];

        // 2. Role-overlap filtering done in C#, not SQL — avoids a fragile
        //    LIKE-chain per role and keeps the ",Role A,Role B," delimiter
        //    convention (see SdrNotificationService.AlertAsync) as an
        //    implementation detail of this one method, not something every
        //    future caller needs to know how to query correctly.
        var roleSet = userRoles.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var matched = candidates
            .Where(n => n.TargetRoles is not null
                     && n.TargetRoles.Split(',', StringSplitOptions.RemoveEmptyEntries)
                            .Any(r => roleSet.Contains(r)))
            .ToList();

        if (matched.Count == 0) return [];

        // 3. Read status for THIS user — plain Guid scalar projection, no
        //    entity/conversion involved, Database.SqlQuery<Guid> is the
        //    correct tool per rule 5.33 (only entity-shaped, HasConversion-
        //    bearing results need FromSqlInterpolated on a real DbSet).
        //    Fetches all of this user's read notification IDs for the
        //    tenant rather than a parameterized IN-list against the matched
        //    set — simpler, avoids building a dynamic IN clause, and this
        //    table is not expected to grow large enough for that to matter.
        var readIds = await db.Database
            .SqlQuery<Guid>($"""
                SELECT SdrNotificationId FROM marketing.SdrNotificationReads
                WHERE TenantId = {tenantId} AND UserId = {userId}
                """)
            .ToListAsync(ct);
        var readSet = readIds.ToHashSet();

        return matched
            .Select(n => new SdrNotificationListItem(
                n.Id.Value, n.ContactId, n.Message, n.CreatedAt,
                IsRead: readSet.Contains(n.Id.Value)))
            .ToList();
    }

    public async Task<int> GetUnreadCountForUserAsync(
        Guid tenantId, Guid businessUnitId, Guid userId, IReadOnlyList<string> userRoles,
        CancellationToken ct = default)
    {
        // Reuses ListForUserAsync rather than duplicating the role-overlap/
        // read-status logic — this table is not expected to be large enough
        // for the extra materialization to matter, and having ONE place that
        // decides "is this notification relevant and unread for this user"
        // is worth more than the minor efficiency loss. Revisit only if this
        // specific query shows up as a real hot path.
        var items = await ListForUserAsync(tenantId, businessUnitId, userId, userRoles, ct);
        return items.Count(i => !i.IsRead);
    }

    public async Task MarkReadAsync(
        Guid tenantId, Guid sdrNotificationId, Guid userId, CancellationToken ct = default)
    {
        var alreadyRead = await db.Database
            .SqlQuery<int>($"""
                SELECT COUNT(*) AS Value FROM marketing.SdrNotificationReads
                WHERE TenantId = {tenantId} AND SdrNotificationId = {sdrNotificationId} AND UserId = {userId}
                """)
            .SingleAsync(ct);

        if (alreadyRead > 0) return;   // idempotent — already read, nothing to do

        var read = SdrNotificationRead.Create(tenantId, new SdrNotificationId(sdrNotificationId), userId);
        db.SdrNotificationReads.Add(read);
        await db.SaveChangesAsync(ct);
    }
}