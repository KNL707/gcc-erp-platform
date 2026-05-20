using IESEnterprise.EnterpriseStructure.Domain.DomainEvents;
using IESEnterprise.EnterpriseStructure.Domain.Exceptions;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;


// =============================================================================
// DEPARTMENT ASSIGNMENT  — owned entity on Department aggregate
// Not an aggregate root — belongs to Department.
// =============================================================================


public sealed class DepartmentAssignment : Entity<DepartmentAssignmentId>
{
    private DepartmentAssignment() : base(new DepartmentAssignmentId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public DepartmentId DepartmentId { get; private set; } = null!;
    public BusinessUnitId BusinessUnitId { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public DateTimeOffset AssignedAt { get; private set; }

    internal static DepartmentAssignment Create(
        TenantId tenantId,
        DepartmentId departmentId,
        BusinessUnitId businessUnitId)
    {
        return new DepartmentAssignment
        {
            Id = DepartmentAssignmentId.New(),
            TenantId = tenantId,
            DepartmentId = departmentId,
            BusinessUnitId = businessUnitId,
            IsActive = true,
            AssignedAt = DateTimeOffset.UtcNow
        };
    }

    internal void Deactivate() => IsActive = false;
}

// =============================================================================
// DEPARTMENT
//
// Cross-cutting organisational unit. Scoped by ScopeType.
//
// Invariants enforced on AssignToBusinessUnit():
//   CorporateCenter  → MUST have zero assignments — throws immediately
//   SharedService    → MUST have 2+ assignments — first assignment allowed,
//                      but Activate() requires >= 2 (Phase 2 concern)
//   BrandOperational → MUST have exactly 1 assignment — blocks second assignment
//
// Phase 1 scope: capture only. No ledger wiring. CostCenterCode is plain string.
// =============================================================================

public sealed class Department : AggregateRoot<DepartmentId>
{
    private readonly List<DepartmentAssignment> _assignments = [];

    private Department() : base(new DepartmentId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public EnterpriseId EnterpriseId { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public DepartmentScopeType ScopeType { get; private set; }
    public CostCenterCode CostCenterCode { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<DepartmentAssignment> Assignments
        => _assignments.AsReadOnly();

    // -------------------------------------------------------------------------
    // Factory
    // -------------------------------------------------------------------------

    public static Department Create(
        TenantId tenantId,
        EnterpriseId enterpriseId,
        string code,
        string name,
        DepartmentScopeType scopeType,
        CostCenterCode costCenterCode)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Department code cannot be empty.");

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Department name cannot be empty.");

        var department = new Department
        {
            Id = DepartmentId.New(),
            TenantId = tenantId,
            EnterpriseId = enterpriseId,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ScopeType = scopeType,
            CostCenterCode = costCenterCode,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };

        department.RaiseDomainEvent(new DepartmentCreated(
            department.Id.Value,
            enterpriseId.Value,
            tenantId.Value,
            department.Name,
            department.Code,
            scopeType.ToString(),
            DateTimeOffset.UtcNow));

        return department;
    }

    // -------------------------------------------------------------------------
    // Behaviour — AssignToBusinessUnit
    // -------------------------------------------------------------------------

    public void AssignToBusinessUnit(BusinessUnitId businessUnitId)
    {
        // CorporateCenter departments belong to the Enterprise — never to a BU
        if (ScopeType == DepartmentScopeType.CorporateCenter)
            throw new DepartmentScopeViolationDomainException(
                $"Department '{Id.Value}' is a Corporate Center department and cannot be assigned to a Business Unit.");

        // BrandOperational departments belong to exactly one BU
        if (ScopeType == DepartmentScopeType.BrandOperational
            && _assignments.Any(a => a.IsActive))
            throw new DepartmentScopeViolationDomainException(
                $"Department '{Id.Value}' is a Brand Operational department and is already assigned to a Business Unit. " +
                "Brand Operational departments can only be assigned to exactly one Business Unit.");

        // Duplicate assignment guard
        if (_assignments.Any(a => a.BusinessUnitId == businessUnitId && a.IsActive))
            throw new DepartmentAlreadyAssignedToBusinessUnitDomainException(
                Id.Value, businessUnitId.Value);

        var assignment = DepartmentAssignment.Create(TenantId, Id, businessUnitId);
        _assignments.Add(assignment);

        RaiseDomainEvent(new BusinessUnitAssignedToDepartment(
            Id.Value,
            businessUnitId.Value,
            TenantId.Value,
            DateTimeOffset.UtcNow));
    }

    // -------------------------------------------------------------------------
    // Behaviour — Deactivate
    // -------------------------------------------------------------------------

    public void Deactivate()
    {
        IsActive = false;

        foreach (var assignment in _assignments.Where(a => a.IsActive))
            assignment.Deactivate();

        RaiseDomainEvent(new DepartmentDeactivated(
            Id.Value,
            TenantId.Value,
            DateTimeOffset.UtcNow));
    }
}