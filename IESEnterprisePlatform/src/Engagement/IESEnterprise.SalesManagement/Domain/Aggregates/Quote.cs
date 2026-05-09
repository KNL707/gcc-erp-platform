using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// An individual line on a Quote.
/// Owned by Quote — no independent lifecycle.
/// </summary>
public sealed class QuoteLine : Entity<Guid>
{
    public string Description { get; private set; } = null!;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal LineTotal => Quantity * UnitPrice;

    // EF Core constructor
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
        Quantity    = quantity;
        UnitPrice   = unitPrice;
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
    public Guid OpportunityId { get; private set; }    // CRM reference — no FK cross-context
    public Guid BusinessUnitId { get; private set; }
    public string QuoteNumber { get; private set; } = null!;
    public QuoteStatus Status { get; private set; }
    public DateOnly ValidUntil { get; private set; }
    public string? Notes { get; private set; }
    public decimal TotalAmount => _lines.Sum(l => l.LineTotal);
    public IReadOnlyList<QuoteLine> Lines => _lines.AsReadOnly();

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
        TenantId       = tenantId;
        OpportunityId  = opportunityId;
        BusinessUnitId = businessUnitId;
        QuoteNumber    = quoteNumber;
        Status         = QuoteStatus.Draft;
        ValidUntil     = validUntil;
        Notes          = notes;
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

    public void Approve()
    {
        if (Status != QuoteStatus.Issued)
            throw new SalesDomainException(
                $"Only an Issued Quote can be Accepted. Current status: {Status}.");

        Status = QuoteStatus.Accepted;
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
