using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Repositories;

// Same convention as SqlServerOpportunityStageAttachmentRepository and the
// other CRM repositories: no dispatcher, no outbox — just db operation +
// SaveChangesAsync. The OpportunityStatusChanged domain event raised by
// OpportunityStageHistory.Create() is not dispatched from here, consistent
// with how this bounded context handles all its other domain events.
public sealed class SqlServerOpportunityStageHistoryRepository(CrmDbContext db)
    : IOpportunityStageHistoryRepository
{
    public async Task AddAsync(OpportunityStageHistory history, CancellationToken ct = default)
    {
        await db.OpportunityStageHistories.AddAsync(history, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<OpportunityStageHistory>> GetByOpportunityIdAsync(
        OpportunityId opportunityId, TenantId tenantId, CancellationToken ct = default) =>
        await db.OpportunityStageHistories
            .Where(h => h.OpportunityId == opportunityId && h.TenantId == tenantId)
            .OrderByDescending(h => h.ChangedAt)
            .ToListAsync(ct);
}