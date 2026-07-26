using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// An individual line on a Quote. Owned by Quote — no independent lifecycle.
/// Unchanged from Session 4 — bundle nesting (ParentQuoteLineId) is Phase B,
/// not this pass.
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
/// Immutable audit record written when a Quote is approved. Unchanged from
/// Session 4.
/// </summary>
public sealed class QuoteApprovalAudit
{
    public Guid ApproverId { get; private set; }
    public string ApproverName { get; private set; } = null!;
    public string ApproverRole { get; private set; } = null!;
    public decimal MaxDiscountPercent { get; private set; }
    public DateTimeOffset ApprovedAt { get; private set; }
    public bool? TriggeredByDiscountThreshold { get; private set; }
    public string? RequiredApproverRole { get; private set; }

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
/// PHASE A ADDITIONS (this session) — header fields matching Salesforce
/// CPQ's QuoteModel: AccountId/ContactId/SalesRepUserId (flat FK fields,
/// exactly matching how Salesforce's own SBQQ__Quote__c stores Account__c/
/// Contact__c directly on the row — no nested cross-context object, per
/// rule 5.26's lookup-dictionary pattern for display), plus
/// AdditionalDiscountPercent/MarkupPercent (Salesforce's
/// applyAdditionalDiscountLast / markup fields).
///
/// PRICING WATERFALL (matches Salesforce's netTotal -> customerTotal split):
///   TotalAmount   = sum(line.UnitPrice * line.Quantity)              [Salesforce: netTotal]
///   CustomerTotal = TotalAmount * (1 - AdditionalDiscountPercent/100)
///                                * (1 + MarkupPercent/100)            [Salesforce: customerTotal]
///
/// TotalDiscountPercent (the ONLY basis ApproveQuoteHandler uses for the
/// Discount Authority check) is now computed against CustomerTotal, not
/// TotalAmount. This is deliberate and load-bearing: if it used TotalAmount,
/// a salesperson could apply an 80% AdditionalDiscountPercent at the header
/// and bypass the Discount Authority Matrix entirely, since header discount
/// wouldn't be counted. Using CustomerTotal closes that gap.
///
/// Lifecycle:  Draft → Issued → Accepted
///                           → Rejected
///             Any open status → Expired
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

    // ── PHASE A — header fields ─────────────────────────────────────────────
    public Guid? AccountId { get; private set; }
    public Guid? ContactId { get; private set; }
    public Guid? SalesRepUserId { get; private set; }
    public decimal? AdditionalDiscountPercent { get; private set; }
    public decimal? MarkupPercent { get; private set; }

    public decimal TotalAmount => _lines.Sum(l => l.LineTotal);

    /// <summary>
    /// Salesforce's "customerTotal" — TotalAmount after header-level
    /// AdditionalDiscountPercent and MarkupPercent are applied. Equal to
    /// TotalAmount when both header fields are null (0% adjustment) —
    /// existing quotes with no header discount are unaffected.
    /// </summary>
    public decimal CustomerTotal
    {
        get
        {
            var afterDiscount = TotalAmount * (1m - (AdditionalDiscountPercent ?? 0m) / 100m);
            var afterMarkup = afterDiscount * (1m + (MarkupPercent ?? 0m) / 100m);
            return afterMarkup;
        }
    }

    public IReadOnlyList<QuoteLine> Lines => _lines.AsReadOnly();
    public QuoteApprovalAudit? ApprovalAudit { get; private set; }

    /// <summary>
    /// Real, server-computed discount percentage vs. list price, computed
    /// against CustomerTotal (post header-discount/markup) — see class-level
    /// remarks for why this must not use TotalAmount instead. Computed ONLY
    /// over lines with a ListUnitPrice (CPQ-priced lines) — manual lines have
    /// no list-price baseline and are excluded, not treated as 0%.
    /// </summary>
    public decimal TotalDiscountPercent
    {
        get
        {
            var cpqLines = _lines.Where(l => l.ListUnitPrice.HasValue).ToList();
            if (cpqLines.Count == 0) return 0m;

            var listTotal = cpqLines.Sum(l => l.ListUnitPrice!.Value * l.Quantity);
            if (listTotal == 0m) return 0m;

            // Manual (non-CPQ) lines still contribute their actual price to
            // CustomerTotal's numerator via TotalAmount -> CustomerTotal, but
            // have no list-price basis of their own. Scaling CustomerTotal by
            // the CPQ-only proportion of TotalAmount keeps the ratio honest
            // when a quote mixes manual and CPQ lines, rather than silently
            // comparing a partial numerator to a partial denominator.
            var cpqActualTotal = cpqLines.Sum(l => l.UnitPrice * l.Quantity);
            var cpqShareOfCustomerTotal = TotalAmount == 0m
                ? 0m
                : CustomerTotal * (cpqActualTotal / TotalAmount);

            return Math.Round((1m - (cpqShareOfCustomerTotal / listTotal)) * 100m, 2);
        }
    }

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
        string? notes = null,
        // PHASE A — optional trailing params, rule 5.24, no breaking change
        // to any existing caller of the original 6-arg Create().
        Guid? accountId = null,
        Guid? contactId = null,
        Guid? salesRepUserId = null)
    {
        if (opportunityId == Guid.Empty)
            throw new ArgumentException("OpportunityId is required.", nameof(opportunityId));
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));
        if (string.IsNullOrWhiteSpace(quoteNumber))
            throw new ArgumentException("QuoteNumber is required.", nameof(quoteNumber));

        var quote = new Quote(
            QuoteId.New(), tenantId, opportunityId, businessUnitId,
            quoteNumber.Trim(), validUntil, notes?.Trim())
        {
            AccountId = accountId,
            ContactId = contactId,
            SalesRepUserId = salesRepUserId
        };

        quote.RaiseDomainEvent(new QuoteCreated(
            quote.Id.Value, tenantId.Value, businessUnitId,
            opportunityId, quoteNumber, DateTimeOffset.UtcNow));

        return quote;
    }

    /// <summary>
    /// Sets/updates header fields. Draft-only, same editability rule as lines.
    /// No domain event — these are informational/relationship fields, not
    /// lifecycle transitions (same rationale as Opportunity.UpdateValue()).
    /// </summary>
    public void UpdateHeaderDetails(
        Guid? accountId = null,
        Guid? contactId = null,
        Guid? salesRepUserId = null,
        decimal? additionalDiscountPercent = null,
        decimal? markupPercent = null)
    {
        EnsureEditable();

        if (additionalDiscountPercent is decimal adp && (adp < 0 || adp > 100))
            throw new SalesDomainException("AdditionalDiscountPercent must be between 0 and 100.");
        if (markupPercent is decimal mp && mp < 0)
            throw new SalesDomainException("MarkupPercent cannot be negative.");

        AccountId = accountId;
        ContactId = contactId;
        SalesRepUserId = salesRepUserId;
        AdditionalDiscountPercent = additionalDiscountPercent;
        MarkupPercent = markupPercent;
    }

    public void AddLine(string description, int quantity, decimal unitPrice)
    {
        EnsureEditable();
        _lines.Add(new QuoteLine(Guid.NewGuid(), description, quantity, unitPrice));
    }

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
            approverId, approverName, approverRole, maxDiscountPercent,
            DateTimeOffset.UtcNow, triggeredByDiscountThreshold, requiredApproverRole);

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