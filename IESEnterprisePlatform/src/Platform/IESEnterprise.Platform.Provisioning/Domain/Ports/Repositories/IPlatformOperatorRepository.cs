using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

namespace IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;

public interface IPlatformOperatorRepository
{
    Task AddAsync(PlatformOperator op, CancellationToken ct = default);
    Task<PlatformOperator?> FindByEmailAsync(string email, CancellationToken ct = default);
    Task<PlatformOperator?> FindByIdAsync(PlatformOperatorId id, CancellationToken ct = default);
    Task UpdateAsync(PlatformOperator op, CancellationToken ct = default);
    Task<bool> AnyExistsAsync(CancellationToken ct = default);
}