using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.EnterpriseStructure.Domain.DomainEvents;
using IESEnterprise.EnterpriseStructure.Domain.Exceptions;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Domain.Aggregates;


public sealed class Enterprise : AggregateRoot<EnterpriseId>
{
    // -- EF Core private constructor — never Guid.Empty
    private Enterprise() : base(new EnterpriseId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public DateTimeOffset InitialisedAt { get; private set; }

    public static Enterprise Create(
        TenantId tenantId,
        string name,
        string? description = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Enterprise name cannot be empty.");

        var enterprise = new Enterprise
        {
            Id = EnterpriseId.New(),
            TenantId = tenantId,
            Name = name.Trim(),
            Description = description?.Trim(),
            InitialisedAt = DateTimeOffset.UtcNow
        };

        enterprise.RaiseDomainEvent(new EnterpriseCreated(
            enterprise.Id.Value,
            tenantId.Value,
            enterprise.Name,
            DateTimeOffset.UtcNow));

        return enterprise;
    }
}

// =============================================================================
// DIVISION
//
// Sits directly under Enterprise. Provides the organisational grouping lens
// for BusinessUnits.
//
// Lifecycle:  Draft → Active → Inactive
//
// Invariants:
//   - Cannot be activated without at least one active BusinessUnit assigned.
//   - ParentDivisionId self-reference enforces max depth = MaxDepth (Phase 1 = 2).
//   - Cannot self-reference (circular reference guard).
//   - Phase 2: raise MaxDepth to 3 by changing the constant — no migration needed.
// =============================================================================

public sealed class Division : AggregateRoot<DivisionId>
{
    // Phase 1 = 2 levels. Phase 2 = change to 3. One-line change, no migration.
    public const int MaxDepth = 2;

    private Division() : base(new DivisionId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public EnterpriseId EnterpriseId { get; private set; } = null!;
    public DivisionId? ParentDivisionId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public DivisionStatus Status { get; private set; }
    public int Depth { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // -------------------------------------------------------------------------
    // Factory
    // -------------------------------------------------------------------------

    /// <param name="parentDivisionDepth">
    ///   Pass the Depth of the parent Division if ParentDivisionId is set.
    ///   Pass null if this is a root Division (no parent).
    ///   The handler is responsible for loading the parent and passing its depth.
    /// </param>
    public static Division Create(
        TenantId tenantId,
        EnterpriseId enterpriseId,
        string name,
        string? description = null,
        DivisionId? parentDivisionId = null,
        int? parentDivisionDepth = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Division name cannot be empty.");

        // Circular reference guard — cannot be its own parent at creation
        // (full cycle check is done in the handler before calling Create)

        int depth = 1;

        if (parentDivisionId is not null)
        {
            if (parentDivisionDepth is null)
                throw new ArgumentException(
                    "Parent Division depth must be provided when ParentDivisionId is set.");

            depth = parentDivisionDepth.Value + 1;

            if (depth > MaxDepth)
                throw new DivisionMaxDepthExceededDomainException(MaxDepth);
        }

        var division = new Division
        {
            Id = DivisionId.New(),
            TenantId = tenantId,
            EnterpriseId = enterpriseId,
            ParentDivisionId = parentDivisionId,
            Name = name.Trim(),
            Description = description?.Trim(),
            Status = DivisionStatus.Draft,
            Depth = depth,
            CreatedAt = DateTimeOffset.UtcNow
        };

        division.RaiseDomainEvent(new DivisionCreated(
            division.Id.Value,
            enterpriseId.Value,
            tenantId.Value,
            division.Name,
            parentDivisionId?.Value,
            DateTimeOffset.UtcNow));

        return division;
    }

    // -------------------------------------------------------------------------
    // Behaviour — Activate
    // Called by ActivateDivisionCommandHandler after verifying at least
    // one active BusinessUnit exists for this Division.
    // -------------------------------------------------------------------------

    public void Activate(bool hasActiveBusinessUnit)
    {
        if (Status == DivisionStatus.Active)
            throw new DivisionAlreadyActiveDomainException(Id.Value);

        if (!hasActiveBusinessUnit)
            throw new DivisionHasNoBusinessUnitsDomainException(Id.Value);

        Status = DivisionStatus.Active;

        RaiseDomainEvent(new DivisionActivated(
            Id.Value,
            TenantId.Value,
            DateTimeOffset.UtcNow));
    }

    // -------------------------------------------------------------------------
    // Behaviour — Deactivate
    // -------------------------------------------------------------------------

    public void Deactivate()
    {
        if (Status == DivisionStatus.Inactive)
            throw new DivisionAlreadyInactiveDomainException(Id.Value);

        Status = DivisionStatus.Inactive;

        RaiseDomainEvent(new DivisionDeactivated(
            Id.Value,
            TenantId.Value,
            DateTimeOffset.UtcNow));
    }

    // -------------------------------------------------------------------------
    // Behaviour — Rename
    // -------------------------------------------------------------------------

    public void Rename(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            throw new ArgumentException("Division name cannot be empty.");

        var oldName = Name;
        Name = newName.Trim();

        RaiseDomainEvent(new DivisionRenamed(
            Id.Value,
            TenantId.Value,
            oldName,
            Name,
            DateTimeOffset.UtcNow));
    }
}