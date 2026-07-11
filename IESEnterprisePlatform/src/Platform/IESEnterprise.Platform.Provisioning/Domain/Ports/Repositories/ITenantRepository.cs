using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;

namespace IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;

/// <summary>
/// Repository port for the Tenant aggregate.
/// Implemented in the Infrastructure layer by SqlServerTenantRepository.
/// Domain and Application layers depend only on this interface.
/// </summary>
public interface ITenantRepository
{
    /// <summary>
    /// Finds a Tenant by its unique identifier.
    /// Returns null when not found.
    /// </summary>
    Task<Tenant?> FindByIdAsync(TenantId id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds a Tenant by its URL-safe slug.
    /// Returns null when not found.
    /// </summary>
    Task<Tenant?> FindBySlugAsync(TenantSlug slug, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns true when a Tenant with the given slug already exists.
    /// Used to enforce slug uniqueness before creating a new Tenant.
    /// </summary>
    Task<bool> SlugExistsAsync(TenantSlug slug, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a new Tenant to the repository.
    /// Must be called within a Unit of Work transaction.
    /// </summary>
    Task AddAsync(Tenant tenant, CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists changes to an existing Tenant.
    /// Must be called within a Unit of Work transaction.
    /// </summary>
    Task UpdateAsync(Tenant tenant, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all active Tenants.
    /// Used by TenantMigrationOrchestrator during deployments.
    /// </summary>
    Task<IReadOnlyList<Tenant>> GetAllActiveAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all Tenants, regardless of their status.
    /// </summary>
    /// <returns></returns>
    Task<IReadOnlyList<Tenant>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all Tenants currently in the given ProvisioningStatus.
    /// Session 3: used by the OpsPortal Approvals screen to list PendingApproval
    /// tenants (their TenantStatus is still Provisioning at that point, so
    /// GetAllActiveAsync would never surface them).
    /// </summary>
    Task<IReadOnlyList<Tenant>> GetByProvisioningStatusAsync(
        ProvisioningStatus status, CancellationToken cancellationToken = default);

}