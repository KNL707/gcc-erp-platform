using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.EnterpriseStructure.Application.Queries;

// =============================================================================
// QUERIES
// =============================================================================

public sealed record GetEnterpriseByIdQuery(
    Guid TenantId,
    Guid EnterpriseId) : IQuery<EnterpriseDto?>;

public sealed record GetDivisionsByEnterpriseQuery(
    Guid TenantId,
    Guid EnterpriseId) : IQuery<IReadOnlyList<DivisionDto>>;

public sealed record GetBusinessUnitsByDivisionQuery(
    Guid TenantId,
    Guid DivisionId) : IQuery<IReadOnlyList<BusinessUnitDto>>;

/// <summary>
/// Returns all BusinessUnits for a tenant across all divisions.
/// Used by Security screens (role assignment BU picker) where EnterpriseId
/// is not available in context — the picker needs a flat tenant-scoped list.
/// </summary>
[Permission("BusinessUnit:Read")]
public sealed record GetBusinessUnitsByTenantQuery(
    Guid TenantId) : IQuery<IReadOnlyList<BusinessUnitDto>>;

public sealed record GetLegalEntitiesByEnterpriseQuery(
    Guid TenantId,
    Guid EnterpriseId) : IQuery<IReadOnlyList<LegalEntityDto>>;

/// <summary>
/// Returns all LegalEntities for a tenant across all enterprises.
/// Used by DataAccessPolicy screens where EnterpriseId is not
/// available in context — the picker needs a flat tenant-scoped list.
/// </summary>
[Permission("LegalEntity:Read")]
public sealed record GetLegalEntitiesByTenantQuery(
    Guid TenantId) : IQuery<IReadOnlyList<LegalEntityDto>>;

public sealed record GetLegalReportingUnitsByLegalEntityQuery(
    Guid TenantId,
    Guid LegalEntityId) : IQuery<IReadOnlyList<LegalReportingUnitDto>>;

public sealed record GetDepartmentsByEnterpriseQuery(
    Guid TenantId,
    Guid EnterpriseId,
    string? ScopeTypeFilter = null) : IQuery<IReadOnlyList<DepartmentDto>>;

public sealed record GetDepartmentsByBusinessUnitQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IQuery<IReadOnlyList<DepartmentDto>>;

// =============================================================================
// DTOs — output only, never expose aggregates outward
// =============================================================================

public sealed record EnterpriseDto(
    Guid Id,
    string Name,
    string? Description,
    DateTimeOffset InitialisedAt);

public sealed record DivisionDto(
    Guid Id,
    Guid EnterpriseId,
    Guid? ParentDivisionId,
    string Name,
    string? Description,
    string Status,
    int Depth,
    DateTimeOffset CreatedAt);

public sealed record BusinessUnitDto(
    Guid Id,
    Guid DivisionId,
    Guid LegalReportingUnitId,
    string Name,
    string? Description,
    bool IsActive,
    DateTimeOffset CreatedAt);

public sealed record LegalEntityDto(
    Guid Id,
    Guid EnterpriseId,
    string Name,
    bool IsActive,
    DateTimeOffset RegisteredAt);

public sealed record LegalReportingUnitDto(
    Guid Id,
    Guid LegalEntityId,
    string Name,
    string Jurisdiction,
    string TaxRegistrationNumber,
    string TaxJurisdiction,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string Country,
    string? PostalCode,
    bool IsActive);

public sealed record DepartmentDto(
    Guid Id,
    Guid EnterpriseId,
    string Code,
    string Name,
    string ScopeType,
    string CostCenterCode,
    bool IsActive,
    IReadOnlyList<DepartmentAssignmentDto> Assignments);

public sealed record DepartmentAssignmentDto(
    Guid AssignmentId,
    Guid BusinessUnitId,
    bool IsActive,
    DateTimeOffset AssignedAt);