using IESEnterprise.EnterpriseStructure.Domain.Aggregates;
using IESEnterprise.EnterpriseStructure.Domain.Ports.Repositories;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.EnterpriseStructure.Infrastructure.Persistence.Repositories;

public sealed class SqlServerEnterpriseRepository(EnterpriseDbContext db) : IEnterpriseRepository
{
    public async Task<Enterprise?> FindByTenantIdAsync(TenantId tenantId, CancellationToken ct = default) =>
        await db.Enterprises.FirstOrDefaultAsync(e => e.TenantId == tenantId, ct);

    public async Task<bool> ExistsForTenantAsync(TenantId tenantId, CancellationToken ct = default) =>
        await db.Enterprises.AnyAsync(e => e.TenantId == tenantId, ct);

    public async Task AddAsync(Enterprise enterprise, CancellationToken ct = default)
    {
        await db.Enterprises.AddAsync(enterprise, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Enterprise enterprise, CancellationToken ct = default)
    {
        db.Enterprises.Update(enterprise);
        await db.SaveChangesAsync(ct);
    }
}

public sealed class SqlServerLegalEntityRepository(EnterpriseDbContext db) : ILegalEntityRepository
{
    public async Task<LegalEntity?> FindByIdAsync(LegalEntityId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.LegalEntities
            .FirstOrDefaultAsync(e => e.Id == id && e.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<LegalEntity>> GetByEnterpriseIdAsync(
        EnterpriseId enterpriseId, TenantId tenantId, CancellationToken ct = default) =>
        await db.LegalEntities
            .Where(e => e.EnterpriseId == enterpriseId && e.TenantId == tenantId)
            .ToListAsync(ct);

    public async Task AddAsync(LegalEntity legalEntity, CancellationToken ct = default)
    {
        await db.LegalEntities.AddAsync(legalEntity, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(LegalEntity legalEntity, CancellationToken ct = default)
    {
        db.LegalEntities.Update(legalEntity);
        await db.SaveChangesAsync(ct);
    }
}

public sealed class SqlServerBusinessUnitRepository(EnterpriseDbContext db) : IBusinessUnitRepository
{
    public async Task<BusinessUnit?> FindByIdAsync(BusinessUnitId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.BusinessUnits
            .FirstOrDefaultAsync(b => b.Id == id && b.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<BusinessUnit>> GetByLegalEntityIdAsync(
        LegalEntityId legalEntityId, TenantId tenantId, CancellationToken ct = default) =>
        await db.BusinessUnits
            .Where(b => b.DefaultLegalEntityId == legalEntityId && b.TenantId == tenantId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<BusinessUnit>> GetAllActiveAsync(TenantId tenantId, CancellationToken ct = default) =>
        await db.BusinessUnits
            .Where(b => b.TenantId == tenantId && b.IsActive)
            .ToListAsync(ct);

    public async Task AddAsync(BusinessUnit businessUnit, CancellationToken ct = default)
    {
        await db.BusinessUnits.AddAsync(businessUnit, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(BusinessUnit businessUnit, CancellationToken ct = default)
    {
        db.BusinessUnits.Update(businessUnit);
        await db.SaveChangesAsync(ct);
    }
}

public sealed class SqlServerDivisionRepository(EnterpriseDbContext db) : IDivisionRepository
{
    public async Task<Division?> FindByIdAsync(DivisionId id, TenantId tenantId, CancellationToken ct = default) =>
        await db.Divisions
            .FirstOrDefaultAsync(d => d.Id == id && d.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<Division>> GetAllAsync(TenantId tenantId, CancellationToken ct = default) =>
        await db.Divisions
            .Where(d => d.TenantId == tenantId)
            .ToListAsync(ct);

    public async Task AddAsync(Division division, CancellationToken ct = default)
    {
        await db.Divisions.AddAsync(division, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Division division, CancellationToken ct = default)
    {
        db.Divisions.Update(division);
        await db.SaveChangesAsync(ct);
    }
}
