using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;

// Tenant/ID pattern: EF.Property<VOType>(x, "Column") == voInstance, matching
// SqlServerSalesRepositories.cs (confirmed working). EF.Property<Guid> on a VO-mapped
// column crashes with "Object must implement IConvertible".

internal sealed class SqlServerTerritoryAccountAssignmentRepository(SalesDbContext db)
    : ITerritoryAccountAssignmentRepository
{
    public async Task<TerritoryAccountAssignment?> FindByIdAsync(
        TenantId tenantId, TerritoryAccountAssignmentId id, CancellationToken ct = default)
    {
        return await db.TerritoryAccountAssignments
            .Where(x => EF.Property<TerritoryAccountAssignmentId>(x, "Id") == id
                     && EF.Property<TenantId>(x, "TenantId") == tenantId)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<TerritoryAccountAssignment>> ListByTerritoryAsync(
        TenantId tenantId, Guid territoryId, CancellationToken ct = default)
    {
        return await db.TerritoryAccountAssignments
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId && x.TerritoryId == territoryId)
            .OrderByDescending(x => x.EffectiveFrom)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TerritoryAccountAssignment>> ListByAccountAsync(
        TenantId tenantId, Guid accountId, CancellationToken ct = default)
    {
        return await db.TerritoryAccountAssignments
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId && x.AccountId == accountId)
            .OrderByDescending(x => x.EffectiveFrom)
            .ToListAsync(ct);
    }

    public async Task<TerritoryAccountAssignment?> FindActiveForAccountAsync(
        TenantId tenantId, Guid accountId, DateOnly asOf, CancellationToken ct = default)
    {
        return await db.TerritoryAccountAssignments
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId
                        && x.AccountId == accountId
                        && x.EffectiveFrom <= asOf
                        && (x.EffectiveTo == null || x.EffectiveTo >= asOf))
            .OrderByDescending(x => x.EffectiveFrom)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<bool> HasOverlappingAssignmentAsync(
        TenantId tenantId,
        Guid accountId,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo,
        TerritoryAccountAssignmentId? excludeId = null,
        CancellationToken ct = default)
    {
        var candidates = await db.TerritoryAccountAssignments
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId && x.AccountId == accountId)
            .ToListAsync(ct);

        foreach (var row in candidates)
        {
            if (excludeId is not null && row.Id == excludeId)
                continue;
            if (TerritoryAccountAssignment.RangesOverlap(
                    effectiveFrom, effectiveTo, row.EffectiveFrom, row.EffectiveTo))
                return true;
        }

        return false;
    }

    public async Task AddAsync(TerritoryAccountAssignment entity, CancellationToken ct = default)
    {
        db.TerritoryAccountAssignments.Add(entity);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(TerritoryAccountAssignment entity, CancellationToken ct = default)
    {
        db.TerritoryAccountAssignments.Update(entity);
        await db.SaveChangesAsync(ct);
    }
}

internal sealed class SqlServerSalesQuotaRepository(SalesDbContext db) : ISalesQuotaRepository
{
    public async Task<SalesQuota?> FindAsync(
        TenantId tenantId,
        QuotaSubjectType subjectType,
        Guid subjectId,
        QuotaPeriodType periodType,
        DateOnly periodStart,
        CancellationToken ct = default)
    {
        periodStart = SalesQuota.NormalizePeriodStart(periodType, periodStart);

        return await db.SalesQuotas
            .Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId
                        && x.SubjectType == subjectType
                        && x.SubjectId == subjectId
                        && x.PeriodType == periodType
                        && x.PeriodStart == periodStart)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<SalesQuota>> ListAsync(
        TenantId tenantId,
        QuotaPeriodType? periodType = null,
        DateOnly? periodStart = null,
        CancellationToken ct = default)
    {
        var q = db.SalesQuotas.Where(x => EF.Property<TenantId>(x, "TenantId") == tenantId);

        if (periodType is { } pt)
            q = q.Where(x => x.PeriodType == pt);
        if (periodStart is { } ps)
            q = q.Where(x => x.PeriodStart == ps);

        return await q
            .OrderBy(x => x.PeriodStart)
            .ThenBy(x => x.SubjectType)
            .ThenBy(x => x.SubjectId)
            .ToListAsync(ct);
    }

    public async Task AddAsync(SalesQuota entity, CancellationToken ct = default)
    {
        db.SalesQuotas.Add(entity);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(SalesQuota entity, CancellationToken ct = default)
    {
        db.SalesQuotas.Update(entity);
        await db.SaveChangesAsync(ct);
    }
}