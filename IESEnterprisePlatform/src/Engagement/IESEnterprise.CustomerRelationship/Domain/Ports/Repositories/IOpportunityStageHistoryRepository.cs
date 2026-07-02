using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;

public interface IOpportunityStageHistoryRepository
{
    Task AddAsync(OpportunityStageHistory history, CancellationToken ct = default);

    Task<IReadOnlyList<OpportunityStageHistory>> GetByOpportunityIdAsync(
        OpportunityId opportunityId, TenantId tenantId, CancellationToken ct = default);
}