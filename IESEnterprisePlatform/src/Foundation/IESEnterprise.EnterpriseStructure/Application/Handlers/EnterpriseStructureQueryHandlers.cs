using IESEnterprise.EnterpriseStructure.Application.Commands;
using IESEnterprise.EnterpriseStructure.Application.Queries;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.EnterpriseStructure.Infrastructure.Persistence;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.EnterpriseStructure.Application.Handlers;

// ─── GetEnterpriseByIdHandler ─────────────────────────────────────────────────

internal sealed class GetEnterpriseByIdHandler(EnterpriseStructureDbContext db)
    : IRequestHandler<GetEnterpriseByIdQuery, EnterpriseDto?>
{
    public async Task<EnterpriseDto?> Handle(GetEnterpriseByIdQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        return await db.Enterprises
            .Where(e => e.TenantId == tenantId
                     && e.Id == new EnterpriseId(query.EnterpriseId))
            .Select(e => new EnterpriseDto(
                e.Id.Value,
                e.Name,
                e.Description,
                e.InitialisedAt))
            .FirstOrDefaultAsync(ct);
    }
}

// ─── GetEnterpriseByTenantHandler ────────────────────────────────────────────
// Returns the single Enterprise for the current tenant.
// Phase 1: 1 tenant = 1 enterprise. Safe to use FirstOrDefaultAsync.

internal sealed class GetEnterpriseByTenantHandler(EnterpriseStructureDbContext db)
    : IRequestHandler<GetEnterpriseByTenantQuery, EnterpriseDto?>
{
    public async Task<EnterpriseDto?> Handle(GetEnterpriseByTenantQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        return await db.Enterprises
            .Where(e => e.TenantId == tenantId)
            .Select(e => new EnterpriseDto(
                e.Id.Value,
                e.Name,
                e.Description,
                e.InitialisedAt))
            .FirstOrDefaultAsync(ct);
    }
}

// ─── GetDivisionsByEnterpriseHandler ─────────────────────────────────────────

internal sealed class GetDivisionsByEnterpriseHandler(EnterpriseStructureDbContext db)
    : IRequestHandler<GetDivisionsByEnterpriseQuery, IReadOnlyList<DivisionDto>>
{
    public async Task<IReadOnlyList<DivisionDto>> Handle(
        GetDivisionsByEnterpriseQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var enterpriseId = new EnterpriseId(query.EnterpriseId);

        return await db.Divisions
            .Where(d => d.TenantId == tenantId && d.EnterpriseId == enterpriseId)
            .OrderBy(d => d.Depth)
            .ThenBy(d => d.Name)
            .Select(d => new DivisionDto(
                d.Id.Value,
                d.EnterpriseId.Value,
                d.ParentDivisionId == null ? (Guid?)null : d.ParentDivisionId.Value,
                d.Name,
                d.Description,
                d.Status.ToString(),
                d.Depth,
                d.CreatedAt))
            .ToListAsync(ct);
    }
}

// ─── GetBusinessUnitsByDivisionHandler ───────────────────────────────────────

internal sealed class GetBusinessUnitsByDivisionHandler(EnterpriseStructureDbContext db)
    : IRequestHandler<GetBusinessUnitsByDivisionQuery, IReadOnlyList<BusinessUnitDto>>
{
    public async Task<IReadOnlyList<BusinessUnitDto>> Handle(
        GetBusinessUnitsByDivisionQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var divisionId = new DivisionId(query.DivisionId);

        return await db.BusinessUnits
            .Where(bu => bu.TenantId == tenantId && bu.DivisionId == divisionId)
            .OrderBy(bu => bu.Name)
            .Select(bu => new BusinessUnitDto(
                bu.Id.Value,
                bu.DivisionId.Value,
                bu.LegalReportingUnitId.Value,
                bu.Name,
                bu.Description,
                bu.IsActive,
                bu.CreatedAt))
            .ToListAsync(ct);
    }
}

// ─── GetBusinessUnitsByTenantHandler ─────────────────────────────────────────
// NEW — returns flat list of all active BUs for a tenant, across all divisions.
// Used by Security role-assignment pickers that do not have EnterpriseId in context.

internal sealed class GetBusinessUnitsByTenantHandler(EnterpriseStructureDbContext db)
    : IRequestHandler<GetBusinessUnitsByTenantQuery, IReadOnlyList<BusinessUnitDto>>
{
    public async Task<IReadOnlyList<BusinessUnitDto>> Handle(
        GetBusinessUnitsByTenantQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        return await db.BusinessUnits
            .Where(bu => bu.TenantId == tenantId && bu.IsActive)
            .OrderBy(bu => bu.Name)
            .Select(bu => new BusinessUnitDto(
                bu.Id.Value,
                bu.DivisionId.Value,
                bu.LegalReportingUnitId.Value,
                bu.Name,
                bu.Description,
                bu.IsActive,
                bu.CreatedAt))
            .ToListAsync(ct);
    }
}

// ─── GetLegalEntitiesByEnterpriseHandler ─────────────────────────────────────

internal sealed class GetLegalEntitiesByEnterpriseHandler(EnterpriseStructureDbContext db)
    : IRequestHandler<GetLegalEntitiesByEnterpriseQuery, IReadOnlyList<LegalEntityDto>>
{
    public async Task<IReadOnlyList<LegalEntityDto>> Handle(
        GetLegalEntitiesByEnterpriseQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var enterpriseId = new EnterpriseId(query.EnterpriseId);

        return await db.LegalEntities
            .Where(le => le.TenantId == tenantId && le.EnterpriseId == enterpriseId)
            .OrderBy(le => le.Name)
            .Select(le => new LegalEntityDto(
                le.Id.Value,
                le.EnterpriseId.Value,
                le.Name,
                le.IsActive,
                le.RegisteredAt))
            .ToListAsync(ct);
    }
}

// ─── GetLegalEntitiesByTenantHandler ─────────────────────────────────────────
// NEW — returns flat list of all active LegalEntities for a tenant.
// Used by DataAccessPolicy BU/LE pickers where EnterpriseId is not in context.

internal sealed class GetLegalEntitiesByTenantHandler(EnterpriseStructureDbContext db)
    : IRequestHandler<GetLegalEntitiesByTenantQuery, IReadOnlyList<LegalEntityDto>>
{
    public async Task<IReadOnlyList<LegalEntityDto>> Handle(
        GetLegalEntitiesByTenantQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        return await db.LegalEntities
            .Where(le => le.TenantId == tenantId && le.IsActive)
            .OrderBy(le => le.Name)
            .Select(le => new LegalEntityDto(
                le.Id.Value,
                le.EnterpriseId.Value,
                le.Name,
                le.IsActive,
                le.RegisteredAt))
            .ToListAsync(ct);
    }
}

// ─── GetLegalReportingUnitsByLegalEntityHandler ───────────────────────────────

internal sealed class GetLegalReportingUnitsByLegalEntityHandler(EnterpriseStructureDbContext db)
    : IRequestHandler<GetLegalReportingUnitsByLegalEntityQuery, IReadOnlyList<LegalReportingUnitDto>>
{
    public async Task<IReadOnlyList<LegalReportingUnitDto>> Handle(
        GetLegalReportingUnitsByLegalEntityQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var legalEntityId = new LegalEntityId(query.LegalEntityId);

        return await db.LegalReportingUnits
            .Where(lru => lru.TenantId == tenantId && lru.LegalEntityId == legalEntityId)
            .OrderBy(lru => lru.Name)
            .Select(lru => new LegalReportingUnitDto(
                lru.Id.Value,
                lru.LegalEntityId.Value,
                lru.Name,
                lru.JurisdictionCode.ToString(),
                lru.TaxRegistrationNumber.Value,
                lru.TaxJurisdiction,
                lru.AddressLine1,
                lru.AddressLine2,
                lru.City,
                lru.Country,
                lru.PostalCode,
                lru.IsActive))
            .ToListAsync(ct);
    }
}

// ─── GetDepartmentsByEnterpriseHandler ───────────────────────────────────────

internal sealed class GetDepartmentsByEnterpriseHandler(EnterpriseStructureDbContext db)
    : IRequestHandler<GetDepartmentsByEnterpriseQuery, IReadOnlyList<DepartmentDto>>
{
    public async Task<IReadOnlyList<DepartmentDto>> Handle(
        GetDepartmentsByEnterpriseQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var enterpriseId = new EnterpriseId(query.EnterpriseId);

        var dbQuery = db.Departments
            .Include(d => d.Assignments)
            .Where(d => d.TenantId == tenantId && d.EnterpriseId == enterpriseId);

        if (!string.IsNullOrWhiteSpace(query.ScopeTypeFilter)
            && Enum.TryParse<DepartmentScopeType>(query.ScopeTypeFilter, true, out var scopeType))
        {
            dbQuery = dbQuery.Where(d => d.ScopeType == scopeType);
        }

        return await dbQuery
            .OrderBy(d => d.ScopeType)
            .ThenBy(d => d.Name)
            .Select(d => new DepartmentDto(
                d.Id.Value,
                d.EnterpriseId.Value,
                d.Code,
                d.Name,
                d.ScopeType.ToString(),
                d.CostCenterCode.Value,
                d.IsActive,
                d.Assignments
                    .Select(a => new DepartmentAssignmentDto(
                        a.Id.Value,
                        a.BusinessUnitId.Value,
                        a.IsActive,
                        a.AssignedAt))
                    .ToList()))
            .ToListAsync(ct);
    }
}

// ─── GetDepartmentsByBusinessUnitHandler ─────────────────────────────────────

internal sealed class GetDepartmentsByBusinessUnitHandler(EnterpriseStructureDbContext db)
    : IRequestHandler<GetDepartmentsByBusinessUnitQuery, IReadOnlyList<DepartmentDto>>
{
    public async Task<IReadOnlyList<DepartmentDto>> Handle(
        GetDepartmentsByBusinessUnitQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var businessUnitId = new BusinessUnitId(query.BusinessUnitId);

        return await db.Departments
            .Include(d => d.Assignments)
            .Where(d => d.TenantId == tenantId
                     && d.Assignments.Any(a => a.BusinessUnitId == businessUnitId && a.IsActive))
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentDto(
                d.Id.Value,
                d.EnterpriseId.Value,
                d.Code,
                d.Name,
                d.ScopeType.ToString(),
                d.CostCenterCode.Value,
                d.IsActive,
                d.Assignments
                    .Select(a => new DepartmentAssignmentDto(
                        a.Id.Value,
                        a.BusinessUnitId.Value,
                        a.IsActive,
                        a.AssignedAt))
                    .ToList()))
            .ToListAsync(ct);
    }
}