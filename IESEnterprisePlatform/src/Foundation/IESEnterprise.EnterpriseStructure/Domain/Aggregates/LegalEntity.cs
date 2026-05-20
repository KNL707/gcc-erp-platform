using IESEnterprise.EnterpriseStructure.Domain.DomainEvents;
using IESEnterprise.EnterpriseStructure.Domain.Exceptions;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Domain.Aggregates;

// =============================================================================
// LEGAL ENTITY  — registered legal company within the Enterprise
// =============================================================================

public sealed class LegalEntity : AggregateRoot<LegalEntityId>
{
    private LegalEntity() : base(new LegalEntityId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public EnterpriseId EnterpriseId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public DateTimeOffset RegisteredAt { get; private set; }

    public static LegalEntity Create(
        TenantId tenantId,
        EnterpriseId enterpriseId,
        string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Legal Entity name cannot be empty.");

        var entity = new LegalEntity
        {
            Id = LegalEntityId.New(),
            TenantId = tenantId,
            EnterpriseId = enterpriseId,
            Name = name.Trim(),
            IsActive = true,
            RegisteredAt = DateTimeOffset.UtcNow
        };

        entity.RaiseDomainEvent(new LegalEntityCreated(
            entity.Id.Value,
            enterpriseId.Value,
            tenantId.Value,
            entity.Name,
            DateTimeOffset.UtcNow));

        return entity;
    }
}

// =============================================================================
// LEGAL REPORTING UNIT  — GCC tax/compliance reporting unit
// Carries TaxRegistrationNumber VO which validates per jurisdiction.
// =============================================================================

public sealed class LegalReportingUnit : AggregateRoot<LegalReportingUnitId>
{
    private LegalReportingUnit() : base(new LegalReportingUnitId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public LegalEntityId LegalEntityId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public GccJurisdiction JurisdictionCode { get; private set; }
    public TaxRegistrationNumber TaxRegistrationNumber { get; private set; } = null!;
    public string TaxJurisdiction { get; private set; } = null!;
    public string AddressLine1 { get; private set; } = null!;
    public string? AddressLine2 { get; private set; }
    public string City { get; private set; } = null!;
    public string Country { get; private set; } = null!;
    public string? PostalCode { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset RegisteredAt { get; private set; }

    public static LegalReportingUnit Create(
        TenantId tenantId,
        LegalEntityId legalEntityId,
        string name,
        GccJurisdiction JurisdictionCode,
        TaxRegistrationNumber taxRegistrationNumber,
        string taxJurisdiction,
        string addressLine1,
        string? addressLine2,
        string city,
        string country,
        string? postalCode)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Legal Reporting Unit name cannot be empty.");

        var lru = new LegalReportingUnit
        {
            Id = LegalReportingUnitId.New(),
            TenantId = tenantId,
            LegalEntityId = legalEntityId,
            Name = name.Trim(),
            JurisdictionCode = JurisdictionCode,
            TaxRegistrationNumber = taxRegistrationNumber,
            TaxJurisdiction = taxJurisdiction.Trim(),
            AddressLine1 = addressLine1.Trim(),
            AddressLine2 = addressLine2?.Trim(),
            City = city.Trim(),
            Country = country.Trim(),
            PostalCode = postalCode?.Trim(),
            IsActive = true,
            RegisteredAt = DateTimeOffset.UtcNow
        };

        lru.RaiseDomainEvent(new LegalReportingUnitCreated(
            lru.Id.Value,
            legalEntityId.Value,
            tenantId.Value,
            taxRegistrationNumber.Value,
            JurisdictionCode.ToString(),
            DateTimeOffset.UtcNow));

        return lru;
    }
}
