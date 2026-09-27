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

    // ── Primary BU support ──────────────────────────────────────────────
    Task<BusinessUnit?> FindPrimaryByTenantIdAsync(TenantId tenantId, CancellationToken ct);
    Task<BusinessUnit?> FindOldestActiveExcludingAsync(TenantId tenantId, BusinessUnitId excludeId, CancellationToken ct);
    Task<int> CountActiveByTenantIdAsync(TenantId tenantId, CancellationToken ct);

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

public interface IDocumentNumberingConfigRepository
{
    Task<DocumentNumberingConfig?> FindByTenantAndTypeAsync(
        TenantId tenantId, DocumentType documentType, CancellationToken ct = default);

    Task AddAsync(DocumentNumberingConfig config, CancellationToken ct = default);

    /// <summary>
    /// Loads, applies <paramref name="mutate"/>, saves — retrying on
    /// DbUpdateConcurrencyException (RowVersion clash) up to 5 times. The
    /// delegate must be safe to re-run against a freshly reloaded aggregate;
    /// used specifically for ReserveNext(), which is why this isn't a plain
    /// Update(entity) call.
    /// </summary>
    Task<TResult> UpdateWithRetryAsync<TResult>(
        TenantId tenantId,
        DocumentType documentType,
        Func<DocumentNumberingConfig, TResult> mutate,
        CancellationToken ct = default);

    /// <summary>
    /// Raw SQL by design — the standard cross-table join here goes through
    /// DepartmentAssignment.AssignedBusinessUnitId (plain, unconstrained
    /// Guid column, confirmed via DepartmentAssignmentConfiguration) joined
    /// to Department.CostCenterCode (a VO-mapped column). Sales has twice
    /// hit IConvertible crashes attempting comparable joins via LINQ this
    /// session — defaulting to raw SQL here rather than risking a third.
    /// Returns null if no active assignment/department is found.
    /// </summary>
    Task<string?> FindCostCenterCodeForBusinessUnitAsync(
        Guid businessUnitId, TenantId tenantId, CancellationToken ct = default);
}