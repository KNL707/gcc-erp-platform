namespace IESEnterprise.EnterpriseStructure.Domain.ValueObjects;

// ── GCC Jurisdiction ──────────────────────────────────────────────────────────

/// <summary>
/// GCC jurisdictions supported by the platform.
/// ADR-008: GCC Jurisdictions are first-class domain concepts.
/// </summary>

public enum GccJurisdiction
{
    UAE = 1,
    KSA = 2,
    Bahrain = 3,
    Kuwait = 4,
    Oman = 5,
    Qatar = 6,
}

// ---------------------------------------------------------------------------
// DIVISION
// ---------------------------------------------------------------------------

/// <summary>
/// Lifecycle status for a Division.
/// Draft     — created during Setup Wizard; may have zero BUs.
/// Active    — has at least one active BusinessUnit; enforced on Activate().
/// Inactive  — deactivated; BUs still exist but Division is no longer operational.
/// </summary>
public enum DivisionStatus
{
    Draft,
    Active,
    Inactive
}

// ---------------------------------------------------------------------------
// DEPARTMENT
// ---------------------------------------------------------------------------

/// <summary>
/// Determines how a Department is assigned across the organisational hierarchy.
///
/// CorporateCenter  — Group-level department (e.g. Group Finance, Group Legal).
///                    MUST have zero DepartmentAssignments.
///
/// SharedService    — Serves multiple Business Units (e.g. Central IT, Shared HR).
///                    MUST have two or more DepartmentAssignments.
///
/// BrandOperational — Belongs exclusively to one Business Unit (e.g. Store Sales).
///                    MUST have exactly one DepartmentAssignment.
/// </summary>
public enum DepartmentScopeType
{
    CorporateCenter,
    SharedService,
    BrandOperational
}

// ── BusinessFunction ──────────────────────────────────────────────────────────

/// <summary>
/// A named operational capability a BusinessUnit can be enabled for.
/// Exhaustive enumeration — adding values requires a code change and ADR update.
/// </summary>
public enum BusinessFunction
{
    BillingAndRevenueManagement = 1,
    CollectionsManagement = 2,
    CustomerContractManagement = 3,
    CustomerPayments = 4,
    ExpenseManagement = 5,
    IncentiveCompensation = 6,
    MaterialsManagement = 7,
    PayablesInvoicing = 8,
    PayablesPayments = 9,
    Procurement = 10,
    ProcurementContractManagement = 11,
    ProjectAccounting = 12,
    Receiving = 13,
    Requisitioning = 14,
    Sales = 15,
}