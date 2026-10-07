using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlServerForecastPeriodRepository(SalesDbContext db) : IForecastPeriodRepository
{
    public async Task<ForecastPeriod?> FindByIdAsync(TenantId tenantId, ForecastPeriodId id, CancellationToken ct = default)
    {
        // SqlQuery id lookup then track via EF by PK would be ideal; use Guid compare on converter carefully.
        // Period TenantId uses converter — load by Id only then filter in memory for safety.
        var row = await db.ForecastPeriods.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return null;
        return row.TenantId.Value == tenantId.Value ? row : null;
    }

    public async Task<ForecastPeriod?> FindByRangeAsync(
        TenantId tenantId, QuotaPeriodType periodType, DateOnly start, CancellationToken ct = default)
    {
        var rows = await db.Database
            .SqlQuery<PeriodIdRow>($"""
                SELECT Id
                FROM [sales].[ForecastPeriods]
                WHERE TenantId = {tenantId.Value}
                  AND PeriodType = {periodType.ToString()}
                  AND Start = {start}
                """)
            .ToListAsync(ct);

        var id = rows.FirstOrDefault()?.Id;
        if (id is null) return null;
        return await db.ForecastPeriods.FirstOrDefaultAsync(x => x.Id == new ForecastPeriodId(id.Value), ct);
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

    private sealed class PeriodIdRow
    {
        public Guid Id { get; set; }
    }
}

internal sealed class SqlServerForecastSubmissionRepository(SalesDbContext db) : IForecastSubmissionRepository
{
    public async Task<ForecastSubmission?> FindByIdAsync(
        TenantId tenantId, ForecastSubmissionId id, CancellationToken ct = default)
    {
        var row = await db.ForecastSubmissions.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return null;
        return row.TenantId.Value == tenantId.Value ? row : null;
    }

    public async Task<ForecastSubmission?> FindByKeyAsync(
        TenantId tenantId, Guid businessUnitId, Guid periodId, Guid submittedByUserId, CancellationToken ct = default)
    {
        var ids = await db.Database
            .SqlQuery<SubmissionIdRow>($"""
                SELECT Id
                FROM [sales].[ForecastSubmissions]
                WHERE TenantId = {tenantId.Value}
                  AND BusinessUnitId = {businessUnitId}
                  AND PeriodId = {periodId}
                  AND SubmittedByUserId = {submittedByUserId}
                """)
            .ToListAsync(ct);

        var id = ids.FirstOrDefault()?.Id;
        if (id is null) return null;
        return await db.ForecastSubmissions.FirstOrDefaultAsync(x => x.Id == new ForecastSubmissionId(id.Value), ct);
    }

    public async Task<ForecastSubmission?> FindDraftOrReopenedAsync(
        TenantId tenantId, Guid businessUnitId, Guid periodId, Guid submittedByUserId, CancellationToken ct = default)
    {
        var existing = await FindByKeyAsync(tenantId, businessUnitId, periodId, submittedByUserId, ct);
        if (existing is null) return null;
        if (existing.Status is ForecastSubmissionStatus.Draft or ForecastSubmissionStatus.Reopened)
            return existing;
        return null;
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

    private sealed class SubmissionIdRow
    {
        public Guid Id { get; set; }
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
            .Where(x => x.TenantId == tenantId && x.Id == id)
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
