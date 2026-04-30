using IESEnterprise.EnterpriseStructure.Domain.DomainEvents;
using IESEnterprise.EnterpriseStructure.Domain.Exceptions;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Domain.Aggregates;

/// <summary>
/// A government-recognised organisation with the right to own assets,
/// trade, employ people, and file statutory reports.
/// Maps 1:1 to a registered company in a Jurisdiction.
///
/// Invariants:
/// - Must belong to exactly one Enterprise
/// - Must have at least one LegalReportingUnit (created on registration)
/// - TaxRegistrationNumber is validated per GCC Jurisdiction
/// - Name cannot be empty
/// </summary>
public sealed class LegalEntity : AggregateRoot<LegalEntityId>
{
    private readonly List<LegalReportingUnit> _reportingUnits = [];

    public TenantId TenantId { get; private set; } = null!;
    public EnterpriseId EnterpriseId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public GccJurisdiction IdentifyingJurisdiction { get; private set; }
    public TaxRegistrationNumber TaxRegistrationNumber { get; private set; } = null!;
    public Address RegisteredAddress { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public DateTimeOffset RegisteredAt { get; private set; }
    public IReadOnlyList<LegalReportingUnit> ReportingUnits => _reportingUnits.AsReadOnly();

    // EF Core constructor
    private LegalEntity() : base(new LegalEntityId(Guid.NewGuid())) { }

    private LegalEntity(
        LegalEntityId id,
        TenantId tenantId,
        EnterpriseId enterpriseId,
        string name,
        GccJurisdiction jurisdiction,
        TaxRegistrationNumber trn,
        Address address) : base(id)
    {
        TenantId                = tenantId;
        EnterpriseId            = enterpriseId;
        Name                    = name;
        IdentifyingJurisdiction = jurisdiction;
        TaxRegistrationNumber   = trn;
        RegisteredAddress       = address;
        IsActive                = true;
        RegisteredAt            = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Registers a new LegalEntity within an Enterprise.
    /// Automatically creates the primary LegalReportingUnit.
    /// </summary>
    public static LegalEntity Register(
        TenantId tenantId,
        EnterpriseId enterpriseId,
        string name,
        GccJurisdiction jurisdiction,
        TaxRegistrationNumber trn,
        Address address)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new EnterpriseDomainException("LegalEntity name is required.");

        var entity = new LegalEntity(
            LegalEntityId.New(), tenantId, enterpriseId,
            name.Trim(), jurisdiction, trn, address);

        // Create primary reporting unit automatically
        var primaryUnit = LegalReportingUnit.CreatePrimary(entity.Id, name);
        entity._reportingUnits.Add(primaryUnit);

        entity.RaiseDomainEvent(new LegalEntityRegistered(
            entity.Id.Value, enterpriseId.Value, tenantId.Value,
            name, jurisdiction.ToString(), trn.Value,
            DateTimeOffset.UtcNow));

        return entity;
    }

    /// <summary>Updates the LegalEntity display name.</summary>
    public void UpdateName(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            throw new EnterpriseDomainException("LegalEntity name cannot be empty.");

        Name = newName.Trim();

        RaiseDomainEvent(new LegalEntityUpdated(
            Id.Value, TenantId.Value, Name, DateTimeOffset.UtcNow));
    }

    /// <summary>Adds an additional LegalReportingUnit (e.g. a VAT branch).</summary>
    public void AddReportingUnit(string unitName)
    {
        if (string.IsNullOrWhiteSpace(unitName))
            throw new EnterpriseDomainException("LegalReportingUnit name is required.");

        var unit = new LegalReportingUnit(Id, unitName.Trim(), isPrimary: false);
        _reportingUnits.Add(unit);
    }
}

/// <summary>
/// A sub-division of a LegalEntity created to fulfil localised
/// statutory or tax-filing obligations.
/// Owned entity — persisted within the LegalEntity aggregate.
/// </summary>
public sealed class LegalReportingUnit
{
    public Guid Id { get; private set; }
    public LegalEntityId LegalEntityId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public bool IsPrimary { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    internal static LegalReportingUnit CreatePrimary(LegalEntityId legalEntityId, string name) =>
        new(legalEntityId, name, isPrimary: true);

    internal LegalReportingUnit(LegalEntityId legalEntityId, string name, bool isPrimary)
    {
        Id            = Guid.NewGuid();
        LegalEntityId = legalEntityId;
        Name          = name;
        IsPrimary     = isPrimary;
        CreatedAt     = DateTimeOffset.UtcNow;
    }

    // EF Core constructor
    private LegalReportingUnit()
    {
        LegalEntityId = null!;
        Name          = null!;
    }
}
