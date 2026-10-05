using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Application.Services;

public interface ITerritoryAccountAssignmentRepository
{
    Task<TerritoryAccountAssignment?> FindByIdAsync(
        TenantId tenantId, TerritoryAccountAssignmentId id, CancellationToken ct = default);

    Task<IReadOnlyList<TerritoryAccountAssignment>> ListByTerritoryAsync(
        TenantId tenantId, Guid territoryId, CancellationToken ct = default);

    Task<IReadOnlyList<TerritoryAccountAssignment>> ListByAccountAsync(
        TenantId tenantId, Guid accountId, CancellationToken ct = default);

    Task<TerritoryAccountAssignment?> FindActiveForAccountAsync(
        TenantId tenantId, Guid accountId, DateOnly asOf, CancellationToken ct = default);

    Task<bool> HasOverlappingAssignmentAsync(
        TenantId tenantId,
        Guid accountId,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo,
        TerritoryAccountAssignmentId? excludeId = null,
        CancellationToken ct = default);

    Task AddAsync(TerritoryAccountAssignment entity, CancellationToken ct = default);
    Task UpdateAsync(TerritoryAccountAssignment entity, CancellationToken ct = default);
}

public interface ISalesQuotaRepository
{
    Task<SalesQuota?> FindAsync(
        TenantId tenantId,
        QuotaSubjectType subjectType,
        Guid subjectId,
        QuotaPeriodType periodType,
        DateOnly periodStart,
        CancellationToken ct = default);

    Task<IReadOnlyList<SalesQuota>> ListAsync(
        TenantId tenantId,
        QuotaPeriodType? periodType = null,
        DateOnly? periodStart = null,
        CancellationToken ct = default);

    Task AddAsync(SalesQuota entity, CancellationToken ct = default);
    Task UpdateAsync(SalesQuota entity, CancellationToken ct = default);
}
