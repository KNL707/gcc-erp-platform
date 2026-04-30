using IESEnterprise.EnterpriseStructure.Domain.DomainEvents;
using IESEnterprise.EnterpriseStructure.Domain.Exceptions;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Domain.Aggregates;

/// <summary>
/// The single top-level legal and operational umbrella entity for a Tenant.
/// One Enterprise per Tenant — enforced by repository.
///
/// Invariants:
/// - Exactly one Enterprise per Tenant
/// - Enterprise must exist before any LegalEntity can be registered
/// - Name is required and cannot be empty
/// </summary>
public sealed class Enterprise : AggregateRoot<EnterpriseId>
{
    public TenantId TenantId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public DateTimeOffset InitialisedAt { get; private set; }

    // EF Core constructor
    private Enterprise() : base(new EnterpriseId(Guid.NewGuid())) { }

    private Enterprise(EnterpriseId id, TenantId tenantId, string name, string? description)
        : base(id)
    {
        TenantId       = tenantId;
        Name           = name;
        Description    = description;
        InitialisedAt  = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Initialises the Enterprise for a Tenant.
    /// Called once per Tenant during the provisioning setup wizard.
    /// </summary>
    public static Enterprise Initialise(TenantId tenantId, string name, string? description = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new EnterpriseDomainException("Enterprise name is required.");

        var enterprise = new Enterprise(
            EnterpriseId.New(), tenantId, name.Trim(), description?.Trim());

        enterprise.RaiseDomainEvent(new EnterpriseInitialised(
            enterprise.Id.Value, tenantId.Value, name, DateTimeOffset.UtcNow));

        return enterprise;
    }

    /// <summary>Updates the Enterprise display name.</summary>
    public void Rename(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            throw new EnterpriseDomainException("Enterprise name cannot be empty.");

        Name = newName.Trim();
    }
}

/// <summary>
/// A business-oriented grouping of BusinessUnits sharing a strategic objective.
/// A profit-centre hierarchy node.
///
/// Invariants:
/// - Name is required
/// - Can be nested under a parent Division (optional)
/// </summary>
public sealed class Division : AggregateRoot<DivisionId>
{
    public TenantId TenantId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public DivisionId? ParentDivisionId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // EF Core constructor
    private Division() : base(new DivisionId(Guid.NewGuid())) { }

    private Division(
        DivisionId id,
        TenantId tenantId,
        string name,
        string? description,
        DivisionId? parentDivisionId) : base(id)
    {
        TenantId        = tenantId;
        Name            = name;
        Description     = description;
        ParentDivisionId = parentDivisionId;
        CreatedAt       = DateTimeOffset.UtcNow;
    }

    /// <summary>Creates a new Division.</summary>
    public static Division Create(
        TenantId tenantId,
        string name,
        string? description = null,
        DivisionId? parentDivisionId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new EnterpriseDomainException("Division name is required.");

        var division = new Division(
            DivisionId.New(), tenantId, name.Trim(),
            description?.Trim(), parentDivisionId);

        division.RaiseDomainEvent(new DivisionCreated(
            division.Id.Value, tenantId.Value, name, DateTimeOffset.UtcNow));

        return division;
    }

    /// <summary>Renames the Division.</summary>
    public void Rename(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            throw new EnterpriseDomainException("Division name cannot be empty.");

        Name = newName.Trim();
    }
}
