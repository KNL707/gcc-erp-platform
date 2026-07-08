// FILE: IESEnterprise.SecurityAndAccess/Domain/Ports/Repositories/SecurityRepositories.cs
// ADD DeleteAsync to IApplicationRoleRepository interface — interfaces only, no implementations.
//
// This file is INTERFACES ONLY per rule 5.5.
// Implementations are in Infrastructure/Persistence/Repositories/SqlServerSecurityRepositories.cs

using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Commands;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;

namespace IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;

// ─── IUserRepository ──────────────────────────────────────────────────────────

// ─── IUserRepository ──────────────────────────────────────────────────────────

public interface IUserRepository
{
    Task<User?> FindByIdAsync(UserId id, TenantId tenantId, CancellationToken ct = default);
    Task<User?> FindByEmailAsync(string email, TenantId tenantId, CancellationToken ct = default);
    Task<bool> ExistsByEmailAsync(string email, TenantId tenantId, CancellationToken ct = default);
    Task<User?> FindByIdWithAssignmentsAsync(UserId id, TenantId tenantId, CancellationToken ct = default);
    Task<PagedResult<User>> ListByTenantAsync(
        TenantId tenantId, bool? isActiveFilter, string? searchTerm,
        CancellationToken ct = default, int page = 1, int pageSize = 25);
    Task AddAsync(User user, CancellationToken ct = default);
    Task UpdateAsync(User user, CancellationToken ct = default);

    /// <summary>
    /// Active users holding an unrevoked assignment to the given role.
    /// Used to populate assignee pickers (e.g. Opportunity "Assigned To").
    /// </summary>
    Task<IReadOnlyList<User>> GetActiveByRoleIdAsync(
        ApplicationRoleId roleId, TenantId tenantId, CancellationToken ct = default);

    /// <summary>
    /// Session 5 addition — resolves which Tenant a given email belongs to,
    /// WITHOUT the normal per-tenant EF query filter (which requires a TenantId
    /// to already be known). Used exclusively by the email-first login step,
    /// before any tenant context exists.
    ///
    /// Returns only the TenantId — never the User entity or any other user data —
    /// to avoid leaking anything beyond "does this email exist, and where" to an
    /// unauthenticated caller. Implementations MUST bypass the tenant query filter
    /// (e.g. via IgnoreQueryFilters()) since no ITenantContext is resolved yet.
    ///
    /// If the same email exists in more than one tenant, implementations return
    /// the first match — cross-tenant duplicate emails are out of scope for the
    /// current SSO work.
    /// </summary>
    Task<TenantId?> FindTenantIdByEmailAsync(string email, CancellationToken ct = default);
}

// ─── IApplicationRoleRepository ──────────────────────────────────────────────

public interface IApplicationRoleRepository
{
    Task<IReadOnlyList<ApplicationRole>> GetByIdsAsync(
        IEnumerable<ApplicationRoleId> ids, CancellationToken ct = default);
    Task<ApplicationRole?> FindByIdAsync(
        ApplicationRoleId id, TenantId tenantId, CancellationToken ct = default);
    Task<ApplicationRole?> FindByNameAsync(
        string name, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<ApplicationRole>> ListByTenantAsync(
        TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(ApplicationRole role, CancellationToken ct = default);
    Task UpdateAsync(ApplicationRole role, CancellationToken ct = default);

    /// <summary>
    /// Deletes a custom (non-system) ApplicationRole.
    /// Called by DeleteApplicationRoleHandler — guard for IsSystemRole enforced in handler.
    /// </summary>
    Task DeleteAsync(ApplicationRole role, CancellationToken ct = default);
}

// ─── IDataAccessPolicyRepository ─────────────────────────────────────────────

public interface IDataAccessPolicyRepository
{
    Task<DataAccessPolicy?> FindByIdAsync(
        DataAccessPolicyId id, TenantId tenantId, CancellationToken ct = default);
    // In IDataAccessPolicyRepository.cs
    Task<IReadOnlyList<DataAccessPolicy>> GetByIdsAsync(
        IEnumerable<DataAccessPolicyId> ids,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DataAccessPolicy>> ListByTenantAsync(
        TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(DataAccessPolicy policy, CancellationToken ct = default);
    Task UpdateAsync(DataAccessPolicy policy, CancellationToken ct = default);

}