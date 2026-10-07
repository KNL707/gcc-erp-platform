using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Application.Services;

public interface IForecastPeriodRepository
{
    Task<ForecastPeriod?> FindByIdAsync(TenantId tenantId, ForecastPeriodId id, CancellationToken ct = default);
    Task<ForecastPeriod?> FindByRangeAsync(TenantId tenantId, QuotaPeriodType periodType, DateOnly start, CancellationToken ct = default);
    Task AddAsync(ForecastPeriod entity, CancellationToken ct = default);
    Task UpdateAsync(ForecastPeriod entity, CancellationToken ct = default);
}

public interface IForecastSubmissionRepository
{
    Task<ForecastSubmission?> FindByIdAsync(TenantId tenantId, ForecastSubmissionId id, CancellationToken ct = default);

    /// <summary>Any status for unique key (Tenant+BU+Period+User) — prevents duplicate insert.</summary>
    Task<ForecastSubmission?> FindByKeyAsync(
        TenantId tenantId, Guid businessUnitId, Guid periodId, Guid submittedByUserId, CancellationToken ct = default);

    Task<ForecastSubmission?> FindDraftOrReopenedAsync(
        TenantId tenantId, Guid businessUnitId, Guid periodId, Guid submittedByUserId, CancellationToken ct = default);

    Task AddAsync(ForecastSubmission entity, CancellationToken ct = default);
    Task UpdateAsync(ForecastSubmission entity, CancellationToken ct = default);
}

public interface IForecastLineRepository
{
    Task<IReadOnlyList<ForecastLine>> ListBySubmissionAsync(Guid tenantId, Guid submissionId, CancellationToken ct = default);
    Task<ForecastLine?> FindAsync(Guid tenantId, Guid submissionId, Guid opportunityId, CancellationToken ct = default);
    Task<ForecastLine?> FindByIdAsync(Guid tenantId, ForecastLineId id, CancellationToken ct = default);
    Task AddAsync(ForecastLine entity, CancellationToken ct = default);
    Task UpdateAsync(ForecastLine entity, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<ForecastLine> entities, CancellationToken ct = default);
}
