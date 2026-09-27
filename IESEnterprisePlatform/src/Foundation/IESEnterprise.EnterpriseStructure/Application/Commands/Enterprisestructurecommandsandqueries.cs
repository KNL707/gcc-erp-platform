using IESEnterprise.EnterpriseStructure.Application.Queries;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using MediatR;

namespace IESEnterprise.EnterpriseStructure.Application.Commands;

// =============================================================================
// ENTERPRISE
// =============================================================================

[Permission("Enterprise:Create")]
public sealed record CreateEnterpriseCommand(
    Guid TenantId,
    string Name,
    string? Description = null) : ICommand<Guid>;

/// <summary>
/// Resolves the single Enterprise for a tenant.
/// Phase 1: one Enterprise per tenant — returns FirstOrDefault.
/// Used by EnterpriseContext in the Blazor Web app to bootstrap all
/// Enterprise Structure screens without requiring a known EnterpriseId.
/// </summary>
public sealed record GetEnterpriseByTenantQuery(Guid TenantId) : IRequest<EnterpriseDto?>;

// =============================================================================
// DIVISION
// =============================================================================

[Permission("Division:Create")]
public sealed record CreateDivisionCommand(
    Guid TenantId,
    Guid EnterpriseId,
    string Name,
    string? Description = null,
    Guid? ParentDivisionId = null) : ICommand<Guid>;

[Permission("Division:Activate")]
public sealed record ActivateDivisionCommand(
    Guid TenantId,
    Guid DivisionId) : ICommand;

[Permission("Division:Deactivate")]
public sealed record DeactivateDivisionCommand(
    Guid TenantId,
    Guid DivisionId) : ICommand;

[Permission("Division:Update")]
public sealed record RenameDivisionCommand(
    Guid TenantId,
    Guid DivisionId,
    string NewName) : ICommand;

// =============================================================================
// BUSINESS UNIT
// =============================================================================

[Permission("BusinessUnit:Create")]
public sealed record CreateBusinessUnitCommand(
    Guid TenantId,
    Guid DivisionId,
    Guid LegalReportingUnitId,
    string Name,
    string? Description = null) : ICommand<Guid>;

[Permission("BusinessUnit:Deactivate")]
public sealed record DeactivateBusinessUnitCommand(
    Guid TenantId,
    Guid BusinessUnitId) : ICommand;


// =============================================================================
// LEGAL ENTITY
// =============================================================================

[Permission("LegalEntity:Create")]
public sealed record CreateLegalEntityCommand(
    Guid TenantId,
    Guid EnterpriseId,
    string Name) : ICommand<Guid>;

// =============================================================================
// LEGAL REPORTING UNIT
// =============================================================================

[Permission("LegalReportingUnit:Create")]
public sealed record CreateLegalReportingUnitCommand(
    Guid TenantId,
    Guid LegalEntityId,
    string Name,
    string Jurisdiction,           // "UAE" | "KSA" | "BHR"
    string TaxRegistrationNumber,
    string TaxJurisdiction,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string Country,
    string? PostalCode) : ICommand<Guid>;

// =============================================================================
// DEPARTMENT
// =============================================================================

[Permission("Department:Create")]
public sealed record CreateDepartmentCommand(
    Guid TenantId,
    Guid EnterpriseId,
    string Code,
    string Name,
    string ScopeType,             // "CorporateCenter" | "SharedService" | "BrandOperational"
    string CostCenterCode) : ICommand<Guid>;

[Permission("Department:AssignBusinessUnit")]
public sealed record AssignDepartmentToBusinessUnitCommand(
    Guid TenantId,
    Guid DepartmentId,
    Guid BusinessUnitId) : ICommand;

[Permission("Department:Deactivate")]
public sealed record DeactivateDepartmentCommand(
    Guid TenantId,
    Guid DepartmentId) : ICommand;
