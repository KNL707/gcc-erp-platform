using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;

namespace IESEnterprise.SalesManagement.Domain.Ports.Repositories;

public interface ITerritoryAssignmentRuleRepository
{
    Task<IReadOnlyList<TerritoryAssignmentRule>> ListActiveByBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);

    Task AddAsync(TerritoryAssignmentRule rule, CancellationToken ct = default);
    Task UpdateAsync(TerritoryAssignmentRule rule, CancellationToken ct = default);
}
