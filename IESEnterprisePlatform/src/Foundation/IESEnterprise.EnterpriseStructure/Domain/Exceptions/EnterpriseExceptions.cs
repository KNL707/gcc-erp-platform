namespace IESEnterprise.EnterpriseStructure.Domain.Exceptions;

// ---------------------------------------------------------------------------
// ENTERPRISE
// ---------------------------------------------------------------------------

public sealed class EnterpriseNotFoundException(Guid enterpriseId)
    : Exception($"Enterprise '{enterpriseId}' was not found.");

// ---------------------------------------------------------------------------
// DIVISION
// ---------------------------------------------------------------------------

public sealed class DivisionNotFoundException(Guid divisionId)
    : Exception($"Division '{divisionId}' was not found.");

/// <summary>
/// Raised when Activate() is called on a Division that has no active BusinessUnits.
/// A Division must have at least one active BusinessUnit before it can be activated.
/// </summary>
public sealed class DivisionHasNoBusinessUnitsDomainException(Guid divisionId)
    : Exception($"Division '{divisionId}' cannot be activated because it has no active Business Units assigned.");

/// <summary>
/// Raised when attempting to activate a Division that is already Active.
/// </summary>
public sealed class DivisionAlreadyActiveDomainException(Guid divisionId)
    : Exception($"Division '{divisionId}' is already Active.");

/// <summary>
/// Raised when attempting to deactivate a Division that is already Inactive.
/// </summary>
public sealed class DivisionAlreadyInactiveDomainException(Guid divisionId)
    : Exception($"Division '{divisionId}' is already Inactive.");

/// <summary>
/// Raised when a Division nesting depth exceeds the configured maximum.
/// Phase 1 maximum is 2. Phase 2 may raise this to 3 by updating Division.MaxDepth.
/// </summary>
public sealed class DivisionMaxDepthExceededDomainException(int maxDepth)
    : Exception($"Division hierarchy cannot exceed {maxDepth} levels.");

/// <summary>
/// Raised when a Division is set as its own parent (circular reference guard).
/// </summary>
public sealed class DivisionCircularReferenceDomainException(Guid divisionId)
    : Exception($"Division '{divisionId}' cannot be set as its own parent.");

// ---------------------------------------------------------------------------
// BUSINESS UNIT
// ---------------------------------------------------------------------------

public sealed class BusinessUnitNotFoundException(Guid businessUnitId)
    : Exception($"Business Unit '{businessUnitId}' was not found.");

public sealed class BusinessUnitAlreadyExistsDomainException(string name)
    : Exception($"A Business Unit with the name '{name}' already exists.");

// ---------------------------------------------------------------------------
// LEGAL ENTITY
// ---------------------------------------------------------------------------

public sealed class LegalEntityNotFoundException(Guid legalEntityId)
    : Exception($"Legal Entity '{legalEntityId}' was not found.");

// ---------------------------------------------------------------------------
// LEGAL REPORTING UNIT
// ---------------------------------------------------------------------------

public sealed class LegalReportingUnitNotFoundException(Guid legalReportingUnitId)
    : Exception($"Legal Reporting Unit '{legalReportingUnitId}' was not found.");

public sealed class DuplicateTaxRegistrationNumberDomainException(string trn)
    : Exception($"Tax Registration Number '{trn}' is already registered.");

// ---------------------------------------------------------------------------
// DEPARTMENT
// ---------------------------------------------------------------------------

public sealed class DepartmentNotFoundException(Guid departmentId)
    : Exception($"Department '{departmentId}' was not found.");

/// <summary>
/// Raised when AssignToBusinessUnit() is called on a CorporateCenter department.
/// CorporateCenter departments must have zero BusinessUnit assignments.
/// </summary>
public sealed class DepartmentScopeViolationDomainException(string message)
    : Exception(message);

/// <summary>
/// Raised when a duplicate BusinessUnit assignment is attempted on a Department.
/// </summary>
public sealed class DepartmentAlreadyAssignedToBusinessUnitDomainException(
    Guid departmentId, Guid businessUnitId)
    : Exception($"Department '{departmentId}' is already assigned to Business Unit '{businessUnitId}'.");