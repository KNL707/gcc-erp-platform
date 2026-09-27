using IESEnterprise.Platform.SharedKernel.Domain.Primitives;

namespace IESEnterprise.EnterpriseStructure.Domain.DomainEvents;

// ---------------------------------------------------------------------------
// ENTERPRISE EVENTS
// ---------------------------------------------------------------------------

public sealed record EnterpriseCreated(
    Guid EnterpriseId,
    Guid TenantId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record EnterpriseInitialised(
    Guid EnterpriseId,
    Guid TenantId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;


// ---------------------------------------------------------------------------
// DIVISION EVENTS
// ---------------------------------------------------------------------------

public sealed record DivisionCreated(
    Guid DivisionId,
    Guid EnterpriseId,
    Guid TenantId,
    string Name,
    Guid? ParentDivisionId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record DivisionActivated(
    Guid DivisionId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record DivisionDeactivated(
    Guid DivisionId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record DivisionRenamed(
    Guid DivisionId,
    Guid TenantId,
    string OldName,
    string NewName,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ---------------------------------------------------------------------------
// BUSINESS UNIT EVENTS
// ---------------------------------------------------------------------------

public sealed record BusinessUnitCreated(
    Guid BusinessUnitId,
    Guid TenantId,
    Guid DivisionId,
    Guid LegalReportingUnitId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record BusinessUnitSetAsPrimary(Guid BusinessUnitId, Guid TenantId, 
    DateTimeOffset OccurredAt) : IDomainEvent;
public sealed record BusinessUnitUnsetAsPrimary(Guid BusinessUnitId, Guid TenantId, 
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record BusinessUnitActivated(
    Guid BusinessUnitId,
    Guid LegalEntityId,
    Guid TenantId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;
public sealed record BusinessUnitDeactivated(
    Guid BusinessUnitId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record BusinessFunctionEnabled(
    Guid BusinessUnitId,
    Guid TenantId,
    string FunctionName,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ---------------------------------------------------------------------------
// LEGAL ENTITY EVENTS
// ---------------------------------------------------------------------------

public sealed record LegalEntityCreated(
    Guid LegalEntityId,
    Guid EnterpriseId,
    Guid TenantId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;
public sealed record LegalEntityRegistered(
    Guid LegalEntityId,
    Guid EnterpriseId,
    Guid TenantId,
    string Name,
    string JurisdictionCode,
    string TaxRegistrationNumber,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record LegalEntityUpdated(
    Guid LegalEntityId,
    Guid TenantId,
    string Name,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ---------------------------------------------------------------------------
// LEGAL REPORTING UNIT EVENTS
// ---------------------------------------------------------------------------

public sealed record LegalReportingUnitCreated(
    Guid LegalReportingUnitId,
    Guid LegalEntityId,
    Guid TenantId,
    string TaxRegistrationNumber,
    string Jurisdiction,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record LedgerAssignedToBusinessUnit(
    Guid BusinessUnitId,
    Guid LedgerId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

// ---------------------------------------------------------------------------
// DEPARTMENT EVENTS
// ---------------------------------------------------------------------------

public sealed record DepartmentCreated(
    Guid DepartmentId,
    Guid EnterpriseId,
    Guid TenantId,
    string Name,
    string Code,
    string ScopeType,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record BusinessUnitAssignedToDepartment(
    Guid DepartmentId,
    Guid BusinessUnitId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record DepartmentDeactivated(
    Guid DepartmentId,
    Guid TenantId,
    DateTimeOffset OccurredAt) : IDomainEvent;
