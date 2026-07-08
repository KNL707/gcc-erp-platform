using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.AuditLog.Domain.Aggregates;
using IESEnterprise.AuditLog.Domain.ValueObjects;

namespace IESEnterprise.AuditLog.Domain.Ports.Repositories;

/// <summary>Append-only repository — deliberately no UpdateAsync, no DeleteAsync.
/// Matches ICampaignResponseRepository's immutable-aggregate idiom.</summary>
public interface IAuditEntryRepository
{
    Task AddAsync(AuditEntry entry, CancellationToken ct = default);

    Task<AuditEntry?> FindByIdAsync(AuditEntryId id, TenantId tenantId, CancellationToken ct = default);

    Task<IReadOnlyList<AuditEntry>> ListByTenantAsync(
        TenantId tenantId, Guid? businessUnitId, string? sourceContext,
        DateTimeOffset? from, DateTimeOffset? to,
        int page, int pageSize, CancellationToken ct = default);
}