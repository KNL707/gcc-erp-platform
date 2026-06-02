using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Commands;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;

// ─── INTERFACES ONLY — no implementations in this file ───────────────────────

public interface IUserRepository
{
    Task<User?> FindByIdAsync(UserId id, TenantId tenantId, CancellationToken ct = default);
    Task<User?> FindByEmailAsync(string email, TenantId tenantId, CancellationToken ct = default);
    Task<bool> ExistsByEmailAsync(string email, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(User user, CancellationToken ct = default);
    Task UpdateAsync(User user, CancellationToken ct = default);

    /// <summary>
    /// Loads user with role assignments and data access policies (for token generation).
    /// </summary>
    Task<User?> FindByIdWithAssignmentsAsync(UserId id, TenantId tenantId, CancellationToken ct = default);

    // Add inside IUserRepository:

    /// <summary>
    /// Paged, optionally filtered list of users for a tenant.
    /// Used by ListUsersQuery. Filtering is applied in SQL.
    /// </summary>
    Task<PagedResult<User>> ListByTenantAsync(TenantId tenantId,bool? isActiveFilter,string? searchTerm,
                                            CancellationToken ct = default,int page = 1,int pageSize = 25);


}

public interface IApplicationRoleRepository
{
    Task<ApplicationRole?> FindByIdAsync(ApplicationRoleId id, TenantId tenantId, CancellationToken ct = default);
    Task<ApplicationRole?> FindByNameAsync(string name, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<ApplicationRole>> ListByTenantAsync(TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(ApplicationRole role, CancellationToken ct = default);
    Task UpdateAsync(ApplicationRole role, CancellationToken ct = default);
    Task<IReadOnlyList<ApplicationRole>> GetByIdsAsync(
        IEnumerable<ApplicationRoleId> ids,
        CancellationToken ct = default);

}

public interface IDataAccessPolicyRepository
{
    Task<DataAccessPolicy?> FindByIdAsync(DataAccessPolicyId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<DataAccessPolicy>> ListByTenantAsync(TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(DataAccessPolicy policy, CancellationToken ct = default);
    Task UpdateAsync(DataAccessPolicy policy, CancellationToken ct = default);
}