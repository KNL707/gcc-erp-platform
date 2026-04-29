using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;

/// <summary>Repository port for the User aggregate.</summary>
public interface IUserRepository
{
    Task<User?> FindByIdAsync(UserId id, TenantId tenantId, CancellationToken ct = default);
    Task<User?> FindByEmailAsync(string email, TenantId tenantId, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string email, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(User user, CancellationToken ct = default);
    Task UpdateAsync(User user, CancellationToken ct = default);
}

/// <summary>Repository port for the ApplicationRole aggregate.</summary>
public interface IApplicationRoleRepository
{
    Task<ApplicationRole?> FindByIdAsync(RoleId id, CancellationToken ct = default);
    Task<ApplicationRole?> FindByNameAsync(string name, CancellationToken ct = default);
    Task<IReadOnlyList<ApplicationRole>> GetByIdsAsync(
        IEnumerable<RoleId> ids, CancellationToken ct = default);
    Task AddAsync(ApplicationRole role, CancellationToken ct = default);
}
