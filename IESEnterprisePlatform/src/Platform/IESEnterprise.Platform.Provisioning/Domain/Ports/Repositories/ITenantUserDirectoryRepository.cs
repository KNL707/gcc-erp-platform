using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.ReadModels;

namespace IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;

/// <summary>
/// Repository port for the TenantUserDirectoryEntry read-model (R2 — Subdomain-
/// First Tenant Resolution plan). Email + slug only — never passwords, never
/// full user records. Implemented in Infrastructure by
/// SqlServerTenantUserDirectoryRepository.
/// </summary>
public interface ITenantUserDirectoryRepository
{
    Task AddAsync(TenantUserDirectoryEntry entry, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TenantUserDirectoryEntry>> FindByEmailAsync(
        string email, CancellationToken cancellationToken = default);

    /// <summary>Consumer idempotency guard — outbox redelivery is expected, not exceptional.</summary>
    Task<bool> ExistsAsync(
        string email, Guid tenantId, CancellationToken cancellationToken = default);
}