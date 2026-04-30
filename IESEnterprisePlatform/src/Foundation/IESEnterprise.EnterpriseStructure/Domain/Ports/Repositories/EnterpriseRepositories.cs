using IESEnterprise.EnterpriseStructure.Domain.Aggregates;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Domain.Ports.Repositories;

public interface IEnterpriseRepository
{
    Task<Enterprise?> FindByTenantIdAsync(TenantId tenantId, CancellationToken ct = default);
    Task<bool> ExistsForTenantAsync(TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(Enterprise enterprise, CancellationToken ct = default);
    Task UpdateAsync(Enterprise enterprise, CancellationToken ct = default);
}

public interface ILegalEntityRepository
{
    Task<LegalEntity?> FindByIdAsync(LegalEntityId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<LegalEntity>> GetByEnterpriseIdAsync(EnterpriseId enterpriseId, TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(LegalEntity legalEntity, CancellationToken ct = default);
    Task UpdateAsync(LegalEntity legalEntity, CancellationToken ct = default);
}

public interface IBusinessUnitRepository
{
    Task<BusinessUnit?> FindByIdAsync(BusinessUnitId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<BusinessUnit>> GetByLegalEntityIdAsync(LegalEntityId legalEntityId, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<BusinessUnit>> GetAllActiveAsync(TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(BusinessUnit businessUnit, CancellationToken ct = default);
    Task UpdateAsync(BusinessUnit businessUnit, CancellationToken ct = default);
}

public interface IDivisionRepository
{
    Task<Division?> FindByIdAsync(DivisionId id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<Division>> GetAllAsync(TenantId tenantId, CancellationToken ct = default);
    Task AddAsync(Division division, CancellationToken ct = default);
    Task UpdateAsync(Division division, CancellationToken ct = default);
}
