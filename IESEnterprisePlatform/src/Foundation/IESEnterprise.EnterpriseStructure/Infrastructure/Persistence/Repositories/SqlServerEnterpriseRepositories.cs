using IESEnterprise.EnterpriseStructure.Domain.Aggregates;
using IESEnterprise.EnterpriseStructure.Domain.Ports.Repositories;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Polly;

namespace IESEnterprise.EnterpriseStructure.Infrastructure.Persistence.Repositories;

// ---------------------------------------------------------------------------
// ENTERPRISE
// ---------------------------------------------------------------------------

internal sealed class SqlServerEnterpriseRepository(EnterpriseStructureDbContext db)
    : IEnterpriseRepository
{
    public async Task<Enterprise?> FindByIdAsync(
        EnterpriseId id, TenantId tenantId, CancellationToken ct)
        => await db.Enterprises
            .FirstOrDefaultAsync(e => e.Id == id && e.TenantId == tenantId, ct);

    public async Task AddAsync(Enterprise enterprise, CancellationToken ct)
    {
        await db.Enterprises.AddAsync(enterprise, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Enterprise enterprise, CancellationToken ct)
    {
        db.Enterprises.Update(enterprise);
        await db.SaveChangesAsync(ct);
    }

}



// ---------------------------------------------------------------------------
// DIVISION
// ---------------------------------------------------------------------------

internal sealed class SqlServerDivisionRepository(EnterpriseStructureDbContext db)
    : IDivisionRepository
{
    public async Task<Division?> FindByIdAsync(
        DivisionId id, TenantId tenantId, CancellationToken ct)
        => await db.Divisions
            .FirstOrDefaultAsync(d => d.Id == id && d.TenantId == tenantId, ct);

    public async Task<int?> GetDepthAsync(
        DivisionId id, TenantId tenantId, CancellationToken ct)
        => await db.Divisions
            .Where(d => d.Id == id && d.TenantId == tenantId)
            .Select(d => (int?)d.Depth)
            .FirstOrDefaultAsync(ct);

    public async Task<bool> HasActiveBusinessUnitAsync(
        DivisionId id, TenantId tenantId, CancellationToken ct)
        => await db.BusinessUnits
            .AnyAsync(bu => bu.DivisionId == id
                         && bu.TenantId == tenantId
                         && bu.IsActive, ct);

    public async Task AddAsync(Division division, CancellationToken ct)
    {
        await db.Divisions.AddAsync(division, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Division division, CancellationToken ct)
    {
        db.Divisions.Update(division);
        await db.SaveChangesAsync(ct);
    }
}

// ---------------------------------------------------------------------------
// BUSINESS UNIT
// ---------------------------------------------------------------------------

internal sealed class SqlServerBusinessUnitRepository(EnterpriseStructureDbContext db)
    : IBusinessUnitRepository
{
    public async Task<BusinessUnit?> FindByIdAsync(
        BusinessUnitId id, TenantId tenantId, CancellationToken ct)
        => await db.BusinessUnits
            .FirstOrDefaultAsync(bu => bu.Id == id && bu.TenantId == tenantId, ct);

    public async Task<bool> ExistsByNameAsync(
        string name, TenantId tenantId, CancellationToken ct)
        => await db.BusinessUnits
            .AnyAsync(bu => bu.Name == name && bu.TenantId == tenantId, ct);

    public async Task AddAsync(BusinessUnit businessUnit, CancellationToken ct)
    {
        await db.BusinessUnits.AddAsync(businessUnit, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(BusinessUnit businessUnit, CancellationToken ct)
    {
        db.BusinessUnits.Update(businessUnit);
        await db.SaveChangesAsync(ct);
    }
}

// ---------------------------------------------------------------------------
// LEGAL ENTITY
// ---------------------------------------------------------------------------

internal sealed class SqlServerLegalEntityRepository(EnterpriseStructureDbContext db)
    : ILegalEntityRepository
{
    public async Task<LegalEntity?> FindByIdAsync(
        LegalEntityId id, TenantId tenantId, CancellationToken ct)
        => await db.LegalEntities
            .FirstOrDefaultAsync(le => le.Id == id && le.TenantId == tenantId, ct);

    public async Task AddAsync(LegalEntity legalEntity, CancellationToken ct)
    {
        await db.LegalEntities.AddAsync(legalEntity, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(LegalEntity legalEntity, CancellationToken ct)
    {
        db.LegalEntities.Update(legalEntity);
        await db.SaveChangesAsync(ct);
    }

}

// ---------------------------------------------------------------------------
// LEGAL REPORTING UNIT
// ---------------------------------------------------------------------------

internal sealed class SqlServerLegalReportingUnitRepository(EnterpriseStructureDbContext db)
    : ILegalReportingUnitRepository
{
    public async Task<LegalReportingUnit?> FindByIdAsync(
        LegalReportingUnitId id, TenantId tenantId, CancellationToken ct)
        => await db.LegalReportingUnits
            .FirstOrDefaultAsync(lru => lru.Id == id && lru.TenantId == tenantId, ct);

    public async Task<bool> ExistsByTaxRegistrationNumberAsync(string trn, TenantId tenantId, CancellationToken ct)
    {
        // 1. Wrap the primitive string into your Value Object domain type first
        var taxRegNumber = new TaxRegistrationNumber(trn);

        // 2. Perform the LINQ comparison using matching object types
        return await db.LegalReportingUnits
            .AnyAsync(lru => lru.TaxRegistrationNumber == taxRegNumber && lru.TenantId == tenantId, ct);
    }

    public async Task AddAsync(LegalReportingUnit lru, CancellationToken ct)
    {
        await db.LegalReportingUnits.AddAsync(lru, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(LegalReportingUnit lru, CancellationToken ct)
    {
        db.LegalReportingUnits.Update(lru);
        await db.SaveChangesAsync(ct);
    }
}

// ---------------------------------------------------------------------------
// DEPARTMENT
// ---------------------------------------------------------------------------

internal sealed class SqlServerDepartmentRepository(EnterpriseStructureDbContext db)
    : IDepartmentRepository
{
    public async Task<Department?> FindByIdAsync(
        DepartmentId id, TenantId tenantId, CancellationToken ct)
        => await db.Departments
            .Include(d => d.Assignments)
            .FirstOrDefaultAsync(d => d.Id == id && d.TenantId == tenantId, ct);

    public async Task AddAsync(Department department, CancellationToken ct)
    {
        await db.Departments.AddAsync(department, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Department department, CancellationToken ct)
    {
        db.Departments.Update(department);
        await db.SaveChangesAsync(ct);
    }
}