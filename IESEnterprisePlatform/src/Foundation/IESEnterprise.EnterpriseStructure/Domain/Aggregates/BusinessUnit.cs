using IESEnterprise.EnterpriseStructure.Domain.DomainEvents;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

public sealed class BusinessUnit : AggregateRoot<BusinessUnitId>
{
    private BusinessUnit() : base(new BusinessUnitId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public DivisionId DivisionId { get; private set; } = null!;
    public LegalReportingUnitId LegalReportingUnitId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // -------------------------------------------------------------------------
    // Factory
    // -------------------------------------------------------------------------

    public static BusinessUnit Create(
        TenantId tenantId,
        DivisionId divisionId,
        LegalReportingUnitId legalReportingUnitId,
        string name,
        string? description = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Business Unit name cannot be empty.");

        var bu = new BusinessUnit
        {
            Id = BusinessUnitId.New(),
            TenantId = tenantId,
            DivisionId = divisionId,
            LegalReportingUnitId = legalReportingUnitId,
            Name = name.Trim(),
            Description = description?.Trim(),
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };

        bu.RaiseDomainEvent(new BusinessUnitCreated(
            bu.Id.Value,
            tenantId.Value,
            divisionId.Value,
            legalReportingUnitId.Value,
            bu.Name,
            DateTimeOffset.UtcNow));

        return bu;
    }

    // -------------------------------------------------------------------------
    // Behaviour — Deactivate
    // -------------------------------------------------------------------------

    public void Deactivate()
    {
        IsActive = false;

        RaiseDomainEvent(new BusinessUnitDeactivated(
            Id.Value,
            TenantId.Value,
            DateTimeOffset.UtcNow));
    }
}