using IESEnterprise.Platform.Provisioning.Domain.ReadModels;

public interface ITenantUserDirectoryRepository
{
    Task AddAsync(TenantUserDirectoryEntry entry, CancellationToken ct = default);
    Task<IReadOnlyList<TenantUserDirectoryEntry>> FindByEmailAsync(string email, CancellationToken ct = default);
    Task<bool> ExistsAsync(string email, Guid tenantId, CancellationToken ct = default); // consumer idempotency guard
}