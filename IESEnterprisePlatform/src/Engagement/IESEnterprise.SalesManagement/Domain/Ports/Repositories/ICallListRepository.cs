using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Ports.Repositories;

public interface ICallListRepository
{
    Task<CallList?> FindByIdAsync(CallListId id, TenantId tenantId, CancellationToken ct = default);

    Task AddAsync(CallList callList, CancellationToken ct = default);

    Task UpdateAsync(CallList callList, CancellationToken ct = default);

    /// <summary>
    /// Atomically claims the next Available (or expired-lease) participant.
    /// Single SQL UPDATE TOP (1) OUTPUT — only one concurrent agent wins (rule 5.57).
    /// </summary>
    Task<Guid?> ClaimNextAvailableAsync(
        CallListId callListId,
        TenantId tenantId,
        Guid agentUserId,
        TimeSpan leaseDuration,
        CancellationToken ct = default);
}
