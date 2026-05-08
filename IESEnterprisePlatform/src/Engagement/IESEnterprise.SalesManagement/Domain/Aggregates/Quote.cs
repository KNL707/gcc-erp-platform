using IESEnterprise.Platform.SharedKernel;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

public sealed class QuoteLine : Entity<Guid>
{
    public string Description { get; private set; }
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal LineTotal => Quantity * UnitPrice;

    private QuoteLine() : base(Guid.Empty) { Description = string.Empty; }

    internal QuoteLine(Guid id, string description, int quantity, decimal unitPrice)
        : base(id)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Line description is required.", nameof(description));
        if (quantity < 1)
            throw new ArgumentException("Quantity must be at least 1.", nameof(quantity));
        if (unitPrice < 0)
            throw new ArgumentException("Unit price cannot be negative.", nameof(unitPrice));

        Description = description;
        Quantity = quantity;
        UnitPrice = unitPrice;
    }
}

public sealed class Quote : AggregateRoot<QuoteId>
{
    private readonly List<QuoteLine> _lines = [];

    public string TenantId { get; private set; }       // tenant slug — partition key
    public Guid OpportunityId { get; private set; }
    public Guid BusinessUnitId { get; private set; }
    public string QuoteNumber { get; private set; }
    public QuoteStatus Status { get; private set; }
    public DateOnly ValidUntil { get; private set; }
    public string? Notes { get; private set; }
    public decimal TotalAmount => _lines.Sum(l => l.LineTotal);
    public IReadOnlyList<QuoteLine> Lines => _lines.AsReadOnly();

    private Quote() : base(new QuoteId(Guid.Empty)) { QuoteNumber = string.Empty; TenantId = string.Empty; }

    public static Quote Create(
        string tenantId,
        Guid opportunityId,
        Guid businessUnitId,
        string quoteNumber,
        DateOnly validUntil,
        string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(tenantId))
            throw new ArgumentException("TenantId is required.", nameof(tenantId));
        if (opportunityId == Guid.Empty)
            throw new ArgumentException("OpportunityId is required.", nameof(opportunityId));
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));
        if (string.IsNullOrWhiteSpace(quoteNumber))
            throw new ArgumentException("QuoteNumber is required.", nameof(quoteNumber));

        var quote = new Quote
        {
            Id = QuoteId.New(),
            TenantId = tenantId,
            OpportunityId = opportunityId,
            BusinessUnitId = businessUnitId,
            QuoteNumber = quoteNumber.Trim(),
            Status = QuoteStatus.Draft,
            ValidUntil = validUntil,
            Notes = notes?.Trim()
        };

        quote.RaiseDomainEvent(new QuoteCreated(quote.Id, opportunityId, businessUnitId));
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
            throw new SalesDomainException("Cannot issue a quote with no lines.");
        Status = QuoteStatus.Issued;
        RaiseDomainEvent(new QuoteIssued(Id, OpportunityId, TotalAmount));
    }

    public void Approve()
    {
        if (Status != QuoteStatus.Issued)
            throw new SalesDomainException($"Only an Issued quote can be Accepted. Current status: {Status}.");
        Status = QuoteStatus.Accepted;
        RaiseDomainEvent(new QuoteAccepted(Id, OpportunityId, TotalAmount));
    }

    public void Reject(string reason)
    {
        if (Status != QuoteStatus.Issued)
            throw new SalesDomainException($"Only an Issued quote can be Rejected. Current status: {Status}.");
        Status = QuoteStatus.Rejected;
        RaiseDomainEvent(new QuoteRejected(Id, OpportunityId, reason));
    }

    public void Expire()
    {
        if (Status == QuoteStatus.Accepted || Status == QuoteStatus.Expired) return;
        Status = QuoteStatus.Expired;
    }

    private void EnsureEditable()
    {
        if (Status != QuoteStatus.Draft)
            throw new SalesDomainException($"Quote cannot be modified in status: {Status}.");
    }
}
