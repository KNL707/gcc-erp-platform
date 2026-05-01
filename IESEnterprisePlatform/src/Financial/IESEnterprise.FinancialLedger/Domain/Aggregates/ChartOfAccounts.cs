using IESEnterprise.FinancialLedger.Domain.DomainEvents;
using IESEnterprise.FinancialLedger.Domain.Exceptions;
using IESEnterprise.FinancialLedger.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.FinancialLedger.Domain.Aggregates;

/// <summary>
/// The ordered set of AccountSegments defining how financial transactions
/// are classified and stored.
///
/// ADR-007: STRUCTURALLY IMMUTABLE after the PrimaryLedger is opened.
/// After Lock() is called, no segment can be added, removed, or reordered.
/// This constraint is permanent and by design — changing CoA structure after
/// first posting requires full historical data restatement.
///
/// Invariants:
/// - NaturalAccount segment is required (exactly one)
/// - PrimaryBalancing segment is required (exactly one)
/// - Each SegmentLabel may appear at most once
/// - Maximum 3 balancing segments (Primary + Second + Third)
/// - Structure is frozen after Lock() is called
/// </summary>
public sealed class ChartOfAccounts : AggregateRoot<ChartOfAccountsId>
{
    private readonly List<AccountSegment> _segments = [];

    public TenantId TenantId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public bool IsLocked { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LockedAt { get; private set; }
    public IReadOnlyList<AccountSegment> Segments => _segments.AsReadOnly();

    // EF Core constructor
    private ChartOfAccounts() : base(new ChartOfAccountsId(Guid.NewGuid())) { }

    private ChartOfAccounts(ChartOfAccountsId id, TenantId tenantId, string name) : base(id)
    {
        TenantId  = tenantId;
        Name      = name;
        IsLocked  = false;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Creates a new unlocked ChartOfAccounts.</summary>
    public static ChartOfAccounts Create(TenantId tenantId, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new LedgerDomainException("ChartOfAccounts name is required.");

        return new ChartOfAccounts(ChartOfAccountsId.New(), tenantId, name.Trim());
    }

    /// <summary>
    /// Adds an AccountSegment to the ChartOfAccounts.
    /// Enforces structural rules and duplicate label prevention.
    /// Throws ChartOfAccountsLockedDomainException if already locked.
    /// </summary>
    public void AddSegment(string name, SegmentLabel label, int displayOrder)
    {
        if (IsLocked)
            throw new ChartOfAccountsLockedDomainException(Id);

        if (string.IsNullOrWhiteSpace(name))
            throw new LedgerDomainException("AccountSegment name is required.");

        // Each label may appear at most once except UserDefined
        if (label != SegmentLabel.UserDefined &&
            _segments.Any(s => s.Label == label))
            throw new DuplicateSegmentLabelException(label);

        // Maximum 3 balancing segments
        var balancingLabels = new[]
        {
            SegmentLabel.PrimaryBalancing,
            SegmentLabel.SecondBalancing,
            SegmentLabel.ThirdBalancing,
        };

        if (balancingLabels.Contains(label))
        {
            var existingBalancing = _segments.Count(s => balancingLabels.Contains(s.Label));
            if (existingBalancing >= 3)
                throw new LedgerDomainException(
                    "A ChartOfAccounts may have at most 3 balancing segments.");
        }

        var segment = AccountSegment.Create(Id, TenantId, name, label, displayOrder);
        _segments.Add(segment);

        RaiseDomainEvent(new AccountSegmentAdded(
            segment.Id.Value, Id.Value, TenantId.Value,
            name, label.ToString(), displayOrder,
            DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Locks the ChartOfAccounts structure permanently.
    /// Called by OpenLedgerCommand — not directly by users.
    /// ADR-007: Requires explicit confirmation flag in OpenLedgerCommand.
    /// </summary>
    internal void Lock()
    {
        if (IsLocked) return;

        ValidateRequiredSegments();

        IsLocked = true;
        LockedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new ChartOfAccountsLocked(
            Id.Value, Guid.Empty, TenantId.Value, DateTimeOffset.UtcNow));
    }

    private void ValidateRequiredSegments()
    {
        if (!_segments.Any(s => s.Label == SegmentLabel.NaturalAccount))
            throw new LedgerDomainException(
                "ChartOfAccounts must have exactly one NaturalAccount segment before the ledger can be opened.");

        if (!_segments.Any(s => s.Label == SegmentLabel.PrimaryBalancing))
            throw new LedgerDomainException(
                "ChartOfAccounts must have a PrimaryBalancing segment before the ledger can be opened.");
    }
}

/// <summary>
/// A single dimension within the ChartOfAccounts.
/// Owned entity — cannot exist outside a ChartOfAccounts aggregate.
/// </summary>
public sealed class AccountSegment
{
    public AccountSegmentId Id { get; private set; } = null!;
    public ChartOfAccountsId ChartOfAccountsId { get; private set; } = null!;
    public TenantId TenantId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public SegmentLabel Label { get; private set; }
    public int DisplayOrder { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    internal static AccountSegment Create(
        ChartOfAccountsId coaId,
        TenantId tenantId,
        string name,
        SegmentLabel label,
        int displayOrder) => new()
        {
            Id                = AccountSegmentId.New(),
            ChartOfAccountsId = coaId,
            TenantId          = tenantId,
            Name              = name.Trim(),
            Label             = label,
            DisplayOrder      = displayOrder,
            CreatedAt         = DateTimeOffset.UtcNow,
        };

    // EF Core constructor
    private AccountSegment()
    {
        Id                = null!;
        ChartOfAccountsId = null!;
        TenantId          = null!;
        Name              = null!;
    }
}
