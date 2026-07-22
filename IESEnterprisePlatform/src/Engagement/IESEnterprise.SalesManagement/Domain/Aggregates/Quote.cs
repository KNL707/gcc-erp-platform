using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// An individual line on a Quote. Owned by Quote — no independent lifecycle.
///
/// EXTENDED (Session 2): ProductId/AppliedPricingMethod/PriceBookEntryId are
/// nullable, additive fields (rule 5.24) recording what PricingEngine
/// calculated. All null for lines added via the original manual-price
/// AddLine() — that path is untouched.
///
/// EXTENDED (Session 4): ListUnitPrice — the strategy's raw output BEFORE
/// any PriceRule discount was applied. Needed to compute Quote.TotalDiscountPercent
/// server-side (see Quote.TotalDiscountPercent). Null for manual-price lines,
/// same reasoning as the other CPQ-only fields.
/// </summary>
public sealed class QuoteLine : Entity<Guid>
{
    public string Description { get; private set; } = null!;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal LineTotal => Quantity * UnitPrice;

    public Guid? ProductId { get; private set; }
    public string? AppliedPricingMethod { get; private set; }
    public Guid? PriceBookEntryId { get; private set; }
    public decimal? ListUnitPrice { get; private set; }

    private QuoteLine() : base(Guid.NewGuid()) { }

    // Original constructor — UNCHANGED signature, still used by AddLine().
    internal QuoteLine(Guid id, string description, int quantity, decimal unitPrice)
        : base(id)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Line description is required.", nameof(description));
        if (quantity < 1)
            throw new ArgumentException("Quantity must be at least 1.", nameof(quantity));
        if (unitPrice < 0)
            throw new ArgumentException("Unit price cannot be negative.", nameof(unitPrice));

        Description = description.Trim();
        Quantity = quantity;
        UnitPrice = unitPrice;
    }

    // CPQ-aware constructor — used by AddPricedLine(). Session 4 adds the
    // trailing listUnitPrice parameter.
    internal QuoteLine(
        Guid id, string description, int quantity, decimal unitPrice,
        Guid? productId, string? appliedPricingMethod, Guid? priceBookEntryId,
        decimal? listUnitPrice)
        : base(id)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Line description is required.", nameof(description));
        if (quantity < 1)
            throw new ArgumentException("Quantity must be at least 1.", nameof(quantity));
        if (unitPrice < 0)
            throw new ArgumentException("Unit price cannot be negative.", nameof(unitPrice));

        Description = description.Trim();
        Quantity = quantity;
        UnitPrice = unitPrice;
        ProductId = productId;
        AppliedPricingMethod = appliedPricingMethod;
        PriceBookEntryId = priceBookEntryId;
        ListUnitPrice = listUnitPrice;
    }
}

/// <summary>
/// Immutable audit record written when a Quote is approved.
/// Captures WHO approved, WHAT role they held, and WHAT discount level
/// they authorised — satisfying Image 3 discount authority audit requirements.
/// Owned by Quote — no independent lifecycle. THIS is the real shape,
/// verified against the actual uploaded Quote.cs — no Id, no Comments,
/// no separate QuoteId column (it's an owned entity via OwnsOne).
///
/// EXTENDED (Session 4): TriggeredByDiscountThreshold / RequiredApproverRole
/// record WHY this approval was gated. Both nullable/additive (rule 5.24).
/// </summary>
public sealed class QuoteApprovalAudit
{
    public Guid ApproverId { get; private set; }
    public string ApproverName { get; private set; } = null!;
    public string ApproverRole { get; private set; } = null!;
    public decimal MaxDiscountPercent { get; private set; }
    public DateTimeOffset ApprovedAt { get; private set; }

    /// <summary>True if this quote's discount% required approval beyond
    /// auto-approve authority (i.e. MaxDiscountPercent > 10%, per
    /// DiscountAuthority.RequiredRoleForDiscount's SalesRep bracket).</summary>
    public bool? TriggeredByDiscountThreshold { get; private set; }

    /// <summary>The role DiscountAuthority.RequiredRoleForDiscount() determined
    /// was needed for this MaxDiscountPercent, at the moment of approval.</summary>
    public string? RequiredApproverRole { get; private set; }

    // EF Core constructor
    private QuoteApprovalAudit() { }

    internal QuoteApprovalAudit(
        Guid approverId,
        string approverName,
        string approverRole,
        decimal maxDiscountPercent,
        DateTimeOffset approvedAt,
        bool? triggeredByDiscountThreshold = null,
        string? requiredApproverRole = null)
    {
        ApproverId = approverId;
        ApproverName = approverName;
        ApproverRole = approverRole;
        MaxDiscountPercent = maxDiscountPercent;
        ApprovedAt = approvedAt;
        TriggeredByDiscountThreshold = triggeredByDiscountThreshold;
        RequiredApproverRole = requiredApproverRole;
    }
}

/// <summary>
/// A formal price proposal issued against a CRM Opportunity.
///
/// Lifecycle:  Draft → Issued → Accepted
///                           → Rejected
///             Any open status → Expired
///
/// Invariants:
/// - Cannot issue with no lines
/// - Only Draft quotes can be modified
/// - Only Issued quotes can be Accepted or Rejected
/// - QuoteNumber is unique within a tenant
/// </summary>
public sealed class Quote : AggregateRoot<QuoteId>
{
    private readonly List<QuoteLine> _lines = [];

    public TenantId TenantId { get; private set; } = null!;
    public Guid OpportunityId { get; private set; }
    public Guid BusinessUnitId { get; private set; }
    public string QuoteNumber { get; private set; } = null!;
    public QuoteStatus Status { get; private set; }
    public DateOnly ValidUntil { get; private set; }
    public string? Notes { get; private set; }
    public decimal TotalAmount => _lines.Sum(l => l.LineTotal);
    public IReadOnlyList<QuoteLine> Lines => _lines.AsReadOnly();

    public QuoteApprovalAudit? ApprovalAudit { get; private set; }

    /// <summary>
    /// Real, server-computed discount percentage — the ONLY basis
    /// ApproveQuoteHandler uses for the discount-authority check (Session 4;
    /// previously the handler trusted a caller-supplied MaxDiscountPercent,
    /// which meant the authority check could be trivially bypassed by
    /// declaring a lower number than the quote actually carried — a real,
    /// verified gap in the existing code, not a hypothetical).
    ///
    /// Computed ONLY over lines with a ListUnitPrice (CPQ-priced lines that
    /// went through PricingEngine). Manually-priced lines (ListUnitPrice
    /// null) are EXCLUDED — not treated as 0% discount — because there is
    /// no authoritative baseline to compare a manual line's price against.
    ///
    /// KNOWN GAP, flagged not hidden: a quote made up ENTIRELY of manual
    /// lines returns 0% here, meaning the discount-authority gate does
    /// nothing for a pure-manual quote. Closing this needs a product
    /// decision on what a manual line's "list price" baseline even means —
    /// not something to invent here.
    /// </summary>
    public decimal TotalDiscountPercent
    {
        get
        {
            var cpqLines = _lines.Where(l => l.ListUnitPrice.HasValue).ToList();
            if (cpqLines.Count == 0) return 0m;

            var listTotal = cpqLines.Sum(l => l.ListUnitPrice!.Value * l.Quantity);
            if (listTotal == 0m) return 0m;

            var actualTotal = cpqLines.Sum(l => l.UnitPrice * l.Quantity);
            return Math.Round((1m - (actualTotal / listTotal)) * 100m, 2);
        }
    }

    // EF Core constructor
    private Quote() : base(new QuoteId(Guid.NewGuid())) { }

    private Quote(
        QuoteId id,
        TenantId tenantId,
        Guid opportunityId,
        Guid businessUnitId,
        string quoteNumber,
        DateOnly validUntil,
        string? notes) : base(id)
    {
        TenantId = tenantId;
        OpportunityId = opportunityId;
        BusinessUnitId = businessUnitId;
        QuoteNumber = quoteNumber;
        Status = QuoteStatus.Draft;
        ValidUntil = validUntil;
        Notes = notes;
    }

    public static Quote Create(
        TenantId tenantId,
        Guid opportunityId,
        Guid businessUnitId,
        string quoteNumber,
        DateOnly validUntil,
        string? notes = null)
    {
        if (opportunityId == Guid.Empty)
            throw new ArgumentException("OpportunityId is required.", nameof(opportunityId));
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));
        if (string.IsNullOrWhiteSpace(quoteNumber))
            throw new ArgumentException("QuoteNumber is required.", nameof(quoteNumber));

        var quote = new Quote(
            QuoteId.New(), tenantId, opportunityId, businessUnitId,
            quoteNumber.Trim(), validUntil, notes?.Trim());

        quote.RaiseDomainEvent(new QuoteCreated(
            quote.Id.Value, tenantId.Value, businessUnitId,
            opportunityId, quoteNumber, DateTimeOffset.UtcNow));

        return quote;
    }

    public void AddLine(string description, int quantity, decimal unitPrice)
    {
        EnsureEditable();
        _lines.Add(new QuoteLine(Guid.NewGuid(), description, quantity, unitPrice));
    }

    /// <summary>
    /// CPQ-aware line addition — used by AddQuoteLineCommand's handler once
    /// it has a PricingResult from PricingEngine. Session 4 adds the
    /// trailing listUnitPrice parameter (PricingResult.ListUnitPrice),
    /// preserving the pre-rule-discount price for TotalDiscountPercent.
    /// </summary>
    public void AddPricedLine(
        string description, int quantity, decimal unitPrice,
        Guid productId, string appliedPricingMethod, Guid priceBookEntryId,
        decimal listUnitPrice)
    {
        EnsureEditable();
        _lines.Add(new QuoteLine(
            Guid.NewGuid(), description, quantity, unitPrice,
            productId, appliedPricingMethod, priceBookEntryId, listUnitPrice));
    }

    public void Issue()
    {
        EnsureEditable();
        if (!_lines.Any())
            throw new SalesDomainException("Cannot issue a Quote with no lines.");

        Status = QuoteStatus.Issued;
        RaiseDomainEvent(new QuoteIssued(
            Id.Value, TenantId.Value, OpportunityId,
            TotalAmount, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Approves the quote and writes an immutable audit record.
    /// The application layer (ApproveQuoteHandler) validates discount authority
    /// BEFORE calling this method, computing maxDiscountPercent from
    /// TotalDiscountPercent (Session 4) — NOT from caller input.
    /// </summary>
    public void Approve(
        Guid approverId,
        string approverName,
        string approverRole,
        decimal maxDiscountPercent,
        bool triggeredByDiscountThreshold,
        string requiredApproverRole)
    {
        if (Status != QuoteStatus.Issued)
            throw new SalesDomainException(
                $"Only an Issued Quote can be Accepted. Current status: {Status}.");

        Status = QuoteStatus.Accepted;

        ApprovalAudit = new QuoteApprovalAudit(
            approverId,
            approverName,
            approverRole,
            maxDiscountPercent,
            DateTimeOffset.UtcNow,
            triggeredByDiscountThreshold,
            requiredApproverRole);

        RaiseDomainEvent(new QuoteAccepted(
            Id.Value, TenantId.Value, OpportunityId,
            TotalAmount, DateTimeOffset.UtcNow));
    }

    public void Reject(string reason)
    {
        if (Status != QuoteStatus.Issued)
            throw new SalesDomainException(
                $"Only an Issued Quote can be Rejected. Current status: {Status}.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Rejection reason is required.", nameof(reason));

        Status = QuoteStatus.Rejected;
        RaiseDomainEvent(new QuoteRejected(
            Id.Value, TenantId.Value, OpportunityId,
            reason.Trim(), DateTimeOffset.UtcNow));
    }

    public void Expire()
    {
        if (Status is QuoteStatus.Accepted or QuoteStatus.Expired) return;
        Status = QuoteStatus.Expired;
    }

    private void EnsureEditable()
    {
        if (Status != QuoteStatus.Draft)
            throw new SalesDomainException(
                $"Quote cannot be modified in status: {Status}.");
    }
}