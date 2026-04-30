using IESEnterprise.EnterpriseStructure.Domain.DomainEvents;
using IESEnterprise.EnterpriseStructure.Domain.Exceptions;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Domain.Aggregates;

/// <summary>
/// The atomic operational entity that processes financial transactions,
/// enforces data security, and carries P&amp;L responsibility.
/// Must be assigned to exactly one PrimaryLedger before financial
/// BusinessFunctions can be enabled.
///
/// Invariants (all enforced internally — no public setters):
/// - Must be assigned to exactly one LegalEntity
/// - Financial BusinessFunctions require PrimaryLedger to be assigned first
/// - A deactivated BusinessUnit cannot enable new BusinessFunctions
/// - Duplicate BusinessFunctions are rejected
/// </summary>
public sealed class BusinessUnit : AggregateRoot<BusinessUnitId>
{
    private static readonly HashSet<BusinessFunction> FinancialFunctions =
    [
        BusinessFunction.BillingAndRevenueManagement,
        BusinessFunction.PayablesInvoicing,
        BusinessFunction.MaterialsManagement,
        BusinessFunction.ProjectAccounting,
        BusinessFunction.Receiving,
        BusinessFunction.Requisitioning,
        BusinessFunction.CustomerPayments,
        BusinessFunction.PayablesPayments,
        BusinessFunction.CollectionsManagement,
    ];

    private readonly List<BusinessFunction> _enabledFunctions = [];

    public TenantId TenantId { get; private set; } = null!;
    public LegalEntityId DefaultLegalEntityId { get; private set; } = null!;
    public DivisionId? DivisionId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public LedgerId? PrimaryLedgerId { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyList<BusinessFunction> EnabledFunctions => _enabledFunctions.AsReadOnly();

    // EF Core constructor
    private BusinessUnit() : base(new BusinessUnitId(Guid.NewGuid())) { }

    private BusinessUnit(
        BusinessUnitId id,
        TenantId tenantId,
        LegalEntityId legalEntityId,
        string name,
        string? description,
        DivisionId? divisionId) : base(id)
    {
        TenantId             = tenantId;
        DefaultLegalEntityId = legalEntityId;
        Name                 = name;
        Description          = description;
        DivisionId           = divisionId;
        IsActive             = true;
        CreatedAt            = DateTimeOffset.UtcNow;
    }

    /// <summary>Creates a new active BusinessUnit under a LegalEntity.</summary>
    public static BusinessUnit Create(
        TenantId tenantId,
        LegalEntityId legalEntityId,
        string name,
        string? description = null,
        DivisionId? divisionId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new EnterpriseDomainException("BusinessUnit name is required.");

        var bu = new BusinessUnit(
            BusinessUnitId.New(), tenantId, legalEntityId,
            name.Trim(), description?.Trim(), divisionId);

        bu.RaiseDomainEvent(new BusinessUnitActivated(
            bu.Id.Value, legalEntityId.Value, tenantId.Value,
            name, DateTimeOffset.UtcNow));

        return bu;
    }

    /// <summary>
    /// Assigns a PrimaryLedger to this BusinessUnit.
    /// Required before any financial BusinessFunction can be enabled.
    /// </summary>
    public void AssignPrimaryLedger(LedgerId ledgerId)
    {
        if (!IsActive)
            throw new EnterpriseDomainException(
                $"Cannot assign ledger to deactivated BusinessUnit '{Name}'.");

        PrimaryLedgerId = ledgerId;

        RaiseDomainEvent(new LedgerAssignedToBusinessUnit(
            Id.Value, ledgerId.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Enables a BusinessFunction for this BusinessUnit.
    /// Financial functions require a PrimaryLedger to be assigned first.
    /// </summary>
    public void EnableFunction(BusinessFunction function)
    {
        if (!IsActive)
            throw new EnterpriseDomainException(
                $"Cannot enable function on deactivated BusinessUnit '{Name}'.");

        if (_enabledFunctions.Contains(function))
            throw new BusinessFunctionAlreadyEnabledException(Id, function);

        if (FinancialFunctions.Contains(function) && PrimaryLedgerId is null)
            throw new LedgerRequiredForFunctionException(Id, function);

        _enabledFunctions.Add(function);

        RaiseDomainEvent(new BusinessFunctionEnabled(
            Id.Value, TenantId.Value, function.ToString(), DateTimeOffset.UtcNow));
    }

    /// <summary>Deactivates the BusinessUnit.</summary>
    public void Deactivate()
    {
        if (!IsActive)
            throw new EnterpriseDomainException(
                $"BusinessUnit '{Name}' is already deactivated.");

        IsActive = false;

        RaiseDomainEvent(new BusinessUnitDeactivated(
            Id.Value, TenantId.Value, Name, DateTimeOffset.UtcNow));
    }
}
