using IESEnterprise.EnterpriseStructure.Domain.DomainEvents;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

// UPDATED (this session) — adds IsPrimary, per the "exactly one primary
// BU per tenant, always" decision (WhatsApp inbound-webhook routing needs
// a guaranteed non-null BU to attribute messages to when they arrive on a
// tenant's shared default number, not a BU-specific one).
//
// WHAT THIS FILE CANNOT ENFORCE ALONE: "exactly one primary per tenant" is
// a CROSS-AGGREGATE invariant — this aggregate only knows about itself, not
// sibling BUs for the same tenant. SetAsPrimary()/UnsetAsPrimary() below
// are single-aggregate behaviors; something at the Application layer (a
// command handler) MUST load the tenant's current primary BU (if any),
// call UnsetAsPrimary() on it, call SetAsPrimary() on the new one, and save
// both within the same unit of work — this file has no way to do that
// itself, and calling SetAsPrimary() on one BU in isolation, without also
// unsetting the old one, silently breaks the invariant. See
// BusinessUnitPrimary.SPEC.md for that handler's exact shape.
//
// A DB-level backstop (a filtered unique index — see the SPEC) is strongly
// recommended alongside the application-layer discipline above; app logic
// alone is one missed code path away from two primaries existing at once.
//
// EDGE CASE, RESOLVED (this session): Deactivate() on the current primary
// BU now auto-clears its own IsPrimary flag — see Deactivate() below. But
// CHOOSING A REPLACEMENT primary is a cross-aggregate concern this method
// cannot do by itself (same limitation as SetAsPrimary — this aggregate
// has no visibility into sibling BUs for the same tenant). That
// reassignment MUST happen in the DeactivateBusinessUnitCommand handler,
// which needs updating to: after calling Deactivate() on the target BU (or
// before — see SPEC for ordering), if the deactivated BU WAS primary,
// query the tenant's other active BUs and call SetAsPrimary() on one of
// them (oldest by CreatedAt, matching the migration backfill rule, for
// consistency — see BusinessUnitPrimary.SPEC.md). STILL OPEN: what happens
// if the BU being deactivated is the tenant's ONLY active BU — is
// deactivating it disallowed (throw), or does the tenant temporarily have
// zero active primary BUs until a new one is created/activated? Not
// resolved here — see the SPEC's updated §6.
public sealed class BusinessUnit : AggregateRoot<BusinessUnitId>
{
    private BusinessUnit() : base(new BusinessUnitId(Guid.NewGuid())) { }

    public TenantId TenantId { get; private set; } = null!;
    public DivisionId DivisionId { get; private set; } = null!;
    public LegalReportingUnitId LegalReportingUnitId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; }
    public bool IsPrimary { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // -------------------------------------------------------------------------
    // Factory
    // -------------------------------------------------------------------------

    /// <summary>
    /// isPrimary is a caller-supplied decision, not something this factory
    /// can determine on its own — a static factory has no repository access
    /// to check "is this the tenant's first BU?" or "does the tenant
    /// already have a primary?". The calling command handler is responsible
    /// for that check (see BusinessUnitPrimary.SPEC.md) and passes the
    /// answer in here. Defaults to false so every OTHER existing call site
    /// that constructs a BusinessUnit (not shown in this file) keeps
    /// compiling unchanged — only the specific handler that needs to create
    /// a tenant's first/primary BU needs to pass true explicitly.
    /// </summary>
    public static BusinessUnit Create(
        TenantId tenantId,
        DivisionId divisionId,
        LegalReportingUnitId legalReportingUnitId,
        string name,
        string? description = null,
        bool isPrimary = false)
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
            IsPrimary = isPrimary,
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
    // Behaviour — Primary designation
    // -------------------------------------------------------------------------

    /// <summary>
    /// Marks THIS business unit as its tenant's primary. Does NOT unset any
    /// other BU's primary flag — see this file's header comment. Idempotent
    /// (calling it on an already-primary BU is a no-op, no event raised) so
    /// a command handler retry doesn't produce duplicate domain events.
    /// </summary>
    public void SetAsPrimary()
    {
        if (IsPrimary)
            return;

        IsPrimary = true;

        RaiseDomainEvent(new BusinessUnitSetAsPrimary(Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Unsets primary. Same idempotency note as SetAsPrimary. Deliberately
    /// does NOT check "is some other BU now primary" — that ordering is the
    /// calling handler's responsibility (see this file's header comment).
    /// </summary>
    public void UnsetAsPrimary()
    {
        if (!IsPrimary)
            return;

        IsPrimary = false;

        RaiseDomainEvent(new BusinessUnitUnsetAsPrimary(Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }



    // -------------------------------------------------------------------------
    // Behaviour — Deactivate
    // -------------------------------------------------------------------------

    public void Deactivate()
    {
        // Self-contained part of the fix: never leave a deactivated BU
        // flagged primary. UnsetAsPrimary() is idempotent and raises its
        // own event, so this correctly no-ops if the BU wasn't primary.
        // CHOOSING A REPLACEMENT is NOT handled here — see this file's
        // header comment; that's the calling command handler's job.
        UnsetAsPrimary();

        IsActive = false;
        IsPrimary = false;

        RaiseDomainEvent(new BusinessUnitDeactivated(
            Id.Value,
            TenantId.Value,
            DateTimeOffset.UtcNow));
    }
}