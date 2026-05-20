using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.EnterpriseStructure.Domain.Aggregates;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Domain.Ports.Repositories;

public interface IEnterpriseRepository
{
    Task<Enterprise?> FindByIdAsync(EnterpriseId id, TenantId tenantId, CancellationToken ct);
    Task AddAsync(Enterprise enterprise, CancellationToken ct);
    Task UpdateAsync(Enterprise enterprise, CancellationToken ct);
}

public interface IDivisionRepository
{
    Task<Division?> FindByIdAsync(DivisionId id, TenantId tenantId, CancellationToken ct);

    /// <summary>
    /// Returns the depth of the specified Division.
    /// Used by CreateDivisionCommandHandler to validate MaxDepth before calling Division.Create().
    /// </summary>
    Task<int?> GetDepthAsync(DivisionId id, TenantId tenantId, CancellationToken ct);

    /// <summary>
    /// Returns true if at least one active BusinessUnit exists for this Division.
    /// Used by ActivateDivisionCommandHandler.
    /// </summary>
    Task<bool> HasActiveBusinessUnitAsync(DivisionId id, TenantId tenantId, CancellationToken ct);

    Task AddAsync(Division division, CancellationToken ct);
    Task UpdateAsync(Division division, CancellationToken ct);
}

public interface IBusinessUnitRepository
{
    Task<BusinessUnit?> FindByIdAsync(BusinessUnitId id, TenantId tenantId, CancellationToken ct);
    Task<bool> ExistsByNameAsync(string name, TenantId tenantId, CancellationToken ct);
    Task AddAsync(BusinessUnit businessUnit, CancellationToken ct);
    Task UpdateAsync(BusinessUnit businessUnit, CancellationToken ct);
}

public interface ILegalEntityRepository
{
    Task<LegalEntity?> FindByIdAsync(LegalEntityId id, TenantId tenantId, CancellationToken ct);
    Task AddAsync(LegalEntity legalEntity, CancellationToken ct);
    Task UpdateAsync(LegalEntity legalEntity, CancellationToken ct);
}

public interface ILegalReportingUnitRepository
{
    Task<LegalReportingUnit?> FindByIdAsync(
        LegalReportingUnitId id, TenantId tenantId, CancellationToken ct);

    Task<bool> ExistsByTaxRegistrationNumberAsync(
        string trn, TenantId tenantId, CancellationToken ct);

    Task AddAsync(LegalReportingUnit lru, CancellationToken ct);
    Task UpdateAsync(LegalReportingUnit lru, CancellationToken ct);
}

public interface IDepartmentRepository
{
    Task<Department?> FindByIdAsync(DepartmentId id, TenantId tenantId, CancellationToken ct);
    Task AddAsync(Department department, CancellationToken ct);
    Task UpdateAsync(Department department, CancellationToken ct);
}