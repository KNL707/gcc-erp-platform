using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.AuditLog.Domain.Aggregates;
using IESEnterprise.AuditLog.Domain.ValueObjects;

namespace IESEnterprise.AuditLog.Domain.Ports.Repositories;

/// <summary>Every method now takes tenantSlug explicitly — this context has no
/// ambient-tenant assumption, since it's written from both request and
/// non-request contexts. See AuditLogDbContextResolver.</summary>
public interface IAuditEntryRepository
{
    Task AddAsync(AuditEntry entry, string tenantSlug, CancellationToken ct = default);

    Task<AuditEntry?> FindByIdAsync(
        AuditEntryId id, TenantId tenantId, string tenantSlug, CancellationToken ct = default);

    Task<IReadOnlyList<AuditEntry>> ListByTenantAsync(
        TenantId tenantId, string tenantSlug, Guid? businessUnitId, string? sourceContext,
        DateTimeOffset? from, DateTimeOffset? to,
        int page, int pageSize, CancellationToken ct = default);

    Task<IReadOnlyList<AuditEntry>> GetByEntityAsync(
        TenantId tenantId, string tenantSlug, string entityType, Guid entityId, CancellationToken ct = default);

    /// <summary>
    /// P4-03: total AI tokens recorded for the tenant since <paramref name="since"/> (sum of the
    /// "AiTokensUsed" audit entries' totalTokens). Read-only, uses the (TenantId, OccurredAt) index.
    /// </summary>
    Task<long> SumAiTokensSinceAsync(
        TenantId tenantId, string tenantSlug, DateTimeOffset since, CancellationToken ct = default);
}
