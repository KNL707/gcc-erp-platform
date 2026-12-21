using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerCallListRepository(SalesDbContext db) : ICallListRepository
{
    public async Task<CallList?> FindByIdAsync(CallListId id, TenantId tenantId, CancellationToken ct = default)
    {
        return await db.CallLists
            .Include(x => x.Participants)
            .FirstOrDefaultAsync(
                x => EF.Property<CallListId>(x, "Id") == id
                  && EF.Property<TenantId>(x, "TenantId") == tenantId,
                ct);
    }

    public async Task AddAsync(CallList callList, CancellationToken ct = default)
    {
        await db.CallLists.AddAsync(callList, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(CallList callList, CancellationToken ct = default)
    {
        db.CallLists.Update(callList);
        await db.SaveChangesAsync(ct);
    }

    public async Task<Guid?> ClaimNextAvailableAsync(
        CallListId callListId,
        TenantId tenantId,
        Guid agentUserId,
        TimeSpan leaseDuration,
        CancellationToken ct = default)
    {
        if (agentUserId == Guid.Empty)
            throw new ArgumentException("Agent user id is required.", nameof(agentUserId));
        if (leaseDuration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(leaseDuration));

        var now = DateTimeOffset.UtcNow;
        var expires = now.Add(leaseDuration);

        var rows = await db.Database
            .SqlQuery<ClaimedParticipantRow>($"""
                UPDATE TOP (1) p
                SET
                    p.[Status] = N'Claimed',
                    p.[LeaseOwnerUserId] = {agentUserId},
                    p.[LeaseExpiresAt] = {expires},
                    p.[ClaimedAt] = {now}
                OUTPUT inserted.[CallListParticipantId] AS [ParticipantId]
                FROM [CallListParticipants] AS p
                INNER JOIN [CallLists] AS l ON l.[CallListId] = p.[CallListId]
                WHERE l.[CallListId] = {callListId.Value}
                  AND l.[TenantId] = {tenantId.Value}
                  AND l.[Status] = N'Open'
                  AND (
                        p.[Status] = N'Available'
                     OR (p.[Status] = N'Claimed' AND p.[LeaseExpiresAt] IS NOT NULL AND p.[LeaseExpiresAt] <= {now})
                  )
                """)
            .ToListAsync(ct);

        return rows.Count == 0 ? null : rows[0].ParticipantId;
    }

    private sealed class ClaimedParticipantRow
    {
        public Guid ParticipantId { get; set; }
    }
}
