using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

// Tenant/ID pattern: EF.Property<VOType>(x, "Column") == voInstance, matching
// SqlServerSalesRepositories.cs (confirmed working). Do NOT use
// EF.Property<Guid>(x, "TenantId") against a VO-mapped column: it passes a raw Guid
// through the TenantId value converter and crashes with "Object must implement IConvertible".
//
// ForecastLine.TenantId is compared as a plain Guid (x.TenantId == tenantId), which
// implies it is mapped as Guid, not as the TenantId VO. Left unchanged; verify if it ever crashes.

internal sealed class SqlServerForecastPeriodRepository(SalesDbContext db) : IForecastPeriodRepository
{
    public async Task<ForecastPeriod?> FindByIdAsync(TenantId tenantId, ForecastPeriodId id, CancellationToken ct = default)
    {
        return await db.ForecastPeriods
            .Where(x => EF.Property<ForecastPeriodId>(x, "Id") == id
                     && EF.Property<TenantId>(x, "TenantId") == tenantId)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<ForecastPeriod?> FindByRangeAsync(
        TenantId tenantId, QuotaPeriodType periodType, DateOnly start, CancellationToken ct = default)
    {
        return await db.ForecastPeriods
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId
                     && x.PeriodType == periodType
                     && x.Start == start)
            .FirstOrDefaultAsync(ct);
    }

    public async Task AddAsync(ForecastPeriod entity, CancellationToken ct = default)
    {
        db.ForecastPeriods.Add(entity);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(ForecastPeriod entity, CancellationToken ct = default)
    {
        db.ForecastPeriods.Update(entity);
        await db.SaveChangesAsync(ct);
    }
}

internal sealed class SqlServerForecastSubmissionRepository(SalesDbContext db) : IForecastSubmissionRepository
{
    public async Task<ForecastSubmission?> FindByIdAsync(
        TenantId tenantId, ForecastSubmissionId id, CancellationToken ct = default)
    {
        return await db.ForecastSubmissions
            .Where(x => EF.Property<ForecastSubmissionId>(x, "Id") == id
                     && EF.Property<TenantId>(x, "TenantId") == tenantId)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<ForecastSubmission?> FindDraftOrReopenedAsync(
        TenantId tenantId, Guid businessUnitId, Guid periodId, Guid submittedByUserId, CancellationToken ct = default)
    {
        return await db.ForecastSubmissions
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId
                        && x.BusinessUnitId == businessUnitId
                        && x.PeriodId == periodId
                        && x.SubmittedByUserId == submittedByUserId
                        && (x.Status == ForecastSubmissionStatus.Draft
                            || x.Status == ForecastSubmissionStatus.Reopened))
            .FirstOrDefaultAsync(ct);
    }

    public async Task AddAsync(ForecastSubmission entity, CancellationToken ct = default)
    {
        db.ForecastSubmissions.Add(entity);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(ForecastSubmission entity, CancellationToken ct = default)
    {
        db.ForecastSubmissions.Update(entity);
        await db.SaveChangesAsync(ct);
    }
}

internal sealed class SqlServerForecastLineRepository(SalesDbContext db) : IForecastLineRepository
{
    public async Task<IReadOnlyList<ForecastLine>> ListBySubmissionAsync(
        Guid tenantId, Guid submissionId, CancellationToken ct = default)
    {
        return await db.ForecastLines
            .Where(x => x.TenantId == tenantId && x.SubmissionId == submissionId)
            .ToListAsync(ct);
    }

    public async Task<ForecastLine?> FindAsync(
        Guid tenantId, Guid submissionId, Guid opportunityId, CancellationToken ct = default)
    {
        return await db.ForecastLines
            .Where(x => x.TenantId == tenantId
                        && x.SubmissionId == submissionId
                        && x.OpportunityId == opportunityId)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<ForecastLine?> FindByIdAsync(
        Guid tenantId, ForecastLineId id, CancellationToken ct = default)
    {
        return await db.ForecastLines
            .Where(x => x.TenantId == tenantId
                     && EF.Property<ForecastLineId>(x, "Id") == id)
            .FirstOrDefaultAsync(ct);
    }

    public async Task AddAsync(ForecastLine entity, CancellationToken ct = default)
    {
        db.ForecastLines.Add(entity);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(ForecastLine entity, CancellationToken ct = default)
    {
        db.ForecastLines.Update(entity);
        await db.SaveChangesAsync(ct);
    }

    public async Task AddRangeAsync(IEnumerable<ForecastLine> entities, CancellationToken ct = default)
    {
        db.ForecastLines.AddRange(entities);
        await db.SaveChangesAsync(ct);
    }
}