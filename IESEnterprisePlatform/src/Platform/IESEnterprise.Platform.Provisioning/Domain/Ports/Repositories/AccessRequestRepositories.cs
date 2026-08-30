// Domain/Ports/Repositories/AccessRequestRepositories.cs — interface ONLY
using IESEnterprise.Platform.Provisioning.Domain.Aggregates;

namespace IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;

public interface IAccessRequestRepository
{
    Task AddAsync(AccessRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<AccessRequest>> GetAllAsync(CancellationToken ct = default);
    Task<AccessRequest?> FindByIdAsync(AccessRequestId id, CancellationToken ct = default);
    Task UpdateAsync(AccessRequest request, CancellationToken ct = default);
}