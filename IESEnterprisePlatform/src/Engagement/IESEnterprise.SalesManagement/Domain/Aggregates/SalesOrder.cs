using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>
/// Commercial commitment created from an Accepted Quote or standalone (ADR-023).
/// Lifecycle: Draft → Confirmed → Fulfilled | Cancelled.
/// Lines carry immutable tax snapshot columns (Rule 5.50).
/// </summary>
public sealed partial class SalesOrder : AggregateRoot<SalesOrderId>
{
    private readonly List<SalesOrderLine> _lines = [];

    public TenantId TenantId { get; private set; } = null!;
    public Guid BusinessUnitId { get; private set; }
    public string OrderNumber { get; private set; } = null!;
    public SalesOrderStatus Status { get; private set; }
    public Guid? SourceQuoteId { get; private set; }
    public Guid? OpportunityId { get; private set; }
    public Guid? AccountId { get; private set; }
    public Guid? ContactId { get; private set; }
    /// <summary>SLS-15B-2 — Sales customer master (nullable until promotion complete).</summary>
    public Guid? CustomerId { get; private set; }
    public Guid? SalesRepUserId { get; private set; }
    public string? BuyerTaxRegistrationNumber { get; private set; }
    public string? BaseCurrencyCode { get; private set; }
    public decimal? ExchangeRate { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ConfirmedAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public string? CancelReason { get; private set; }

    public IReadOnlyList<SalesOrderLine> Lines => _lines.AsReadOnly();

    public decimal Subtotal => _lines.Sum(l => l.LineTotal);
    public decimal TotalTax => _lines.Sum(l => l.TaxAmount ?? 0m);
    public decimal GrandTotal => Subtotal + TotalTax;
    /// <summary>Optional link to an Active SalesContract for call-off (SLS-23).</summary>
    public Guid? SalesContractId { get; private set; }

    private SalesOrder() : base(SalesOrderId.New()) { }

    private SalesOrder(
        SalesOrderId id,
        TenantId tenantId,
        Guid businessUnitId,
        string orderNumber,
        Guid? sourceQuoteId,
        Guid? opportunityId,
        Guid? accountId,
        Guid? contactId,
        Guid? salesRepUserId,
        string? buyerTrn,
        string? baseCurrencyCode,
        decimal? exchangeRate,
        Guid? customerId = null) : base(id)
    {
        TenantId = tenantId;
        BusinessUnitId = businessUnitId;
        OrderNumber = orderNumber;
        Status = SalesOrderStatus.Draft;
        SourceQuoteId = sourceQuoteId;
        OpportunityId = opportunityId;
        AccountId = accountId;
        ContactId = contactId;
        SalesRepUserId = salesRepUserId;
        BuyerTaxRegistrationNumber = buyerTrn;
        BaseCurrencyCode = baseCurrencyCode;
        ExchangeRate = exchangeRate;
        CustomerId = customerId;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Factory from an Accepted Quote. Caller supplies order number (DocumentNumbering / allocator).
    /// </summary>
    public static SalesOrder CreateFromAcceptedQuote(
        Quote quote,
        string orderNumber,
        string? buyerTaxRegistrationNumber = null,
        Guid? customerId = null)
    {
        if (quote.Status != QuoteStatus.Accepted)
            throw new SalesDomainException(
                $"SalesOrder can only be created from an Accepted Quote. Current status: {quote.Status}.");

        if (string.IsNullOrWhiteSpace(orderNumber))
            throw new ArgumentException("Order number is required.", nameof(orderNumber));

        var order = new SalesOrder(
            SalesOrderId.New(),
            quote.TenantId,
            quote.BusinessUnitId,
            orderNumber.Trim(),
            quote.Id.Value,
            quote.OpportunityId,
            quote.AccountId,
            quote.ContactId,
            quote.SalesRepUserId,
            buyerTaxRegistrationNumber ?? null,
            quote.BaseCurrencyCode,
            quote.ExchangeRate,
            customerId ?? quote.CustomerId);

        foreach (var line in quote.Lines.Where(l => l.ParentQuoteLineId is null))
        {
            order._lines.Add(SalesOrderLine.FromQuoteLine(line));
        }

        if (order._lines.Count == 0)
            throw new SalesDomainException("Cannot create SalesOrder with no lines.");

        return order;
    }

    /// <summary>SLS-15B-2 — link or re-link commercial customer (idempotent if same id).</summary>
    public void AssignCustomer(Guid customerId)
    {
        if (customerId == Guid.Empty)
            throw new ArgumentException("CustomerId is required.", nameof(customerId));
        CustomerId = customerId;
    }

    public void Confirm()
    {
        if (Status != SalesOrderStatus.Draft)
            throw new SalesDomainException(
                $"Only a Draft SalesOrder can be Confirmed. Current status: {Status}.");

        Status = SalesOrderStatus.Confirmed;
        ConfirmedAt = DateTimeOffset.UtcNow;

        RaiseDomainEvent(new SalesOrderConfirmed(
            Id.Value,
            TenantId.Value,
            BusinessUnitId,
            SourceQuoteId ?? Guid.Empty,
            GrandTotal,
            BaseCurrencyCode ?? "AED",
            SalesRepUserId,
            DateTimeOffset.UtcNow));
    }


    public void Cancel(string reason)
    {
        if (Status is SalesOrderStatus.Cancelled or SalesOrderStatus.Fulfilled)
            throw new SalesDomainException(
                $"Cannot cancel SalesOrder in status {Status}.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Cancel reason is required.", nameof(reason));

        var wasConfirmed = Status == SalesOrderStatus.Confirmed;
        Status = SalesOrderStatus.Cancelled;
        CancelledAt = DateTimeOffset.UtcNow;
        CancelReason = reason.Trim();

        if (wasConfirmed)
        {
            RaiseDomainEvent(new SalesOrderCancelled(
                Id.Value,
                TenantId.Value,
                BusinessUnitId,
                GrandTotal,
                CancelReason,
                DateTimeOffset.UtcNow));
        }
    }

    public void MarkFulfilled()
    {
        if (Status != SalesOrderStatus.Confirmed)
            throw new SalesDomainException(
                $"Only a Confirmed SalesOrder can be Fulfilled. Current status: {Status}.");

        Status = SalesOrderStatus.Fulfilled;
    }


    public void AssignSalesContract(Guid salesContractId)
    {
        if (salesContractId == Guid.Empty)
            throw new ArgumentException("SalesContractId is required.", nameof(salesContractId));
        if (Status != SalesOrderStatus.Draft)
            throw new SalesDomainException("SalesContract can only be assigned on Draft orders.");
        SalesContractId = salesContractId;
    }
}

/// <summary>Owned line on SalesOrder — snapshotted price + tax (Rule 5.50).</summary>
public sealed partial class SalesOrderLine : Entity<Guid>
{
    public string Description { get; private set; } = null!;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal LineTotal => Quantity * UnitPrice;
    public Guid? ProductId { get; private set; }
    public Guid? SourceQuoteLineId { get; private set; }

    public decimal? TaxRate { get; private set; }
    public string? TaxJurisdiction { get; private set; }
    public string? TaxVatCategory { get; private set; }
    public bool? TaxIsInclusive { get; private set; }
    public string? TaxRoundingMethod { get; private set; }
    public decimal? TaxAmount { get; private set; }

    private SalesOrderLine() : base(Guid.NewGuid()) { }

    internal static SalesOrderLine FromQuoteLine(QuoteLine line)
    {
        return new SalesOrderLine
        {
            Description = line.Description,
            Quantity = line.Quantity,
            UnitPrice = line.UnitPrice,
            ProductId = line.ProductId,
            SourceQuoteLineId = line.Id,
            TaxRate = line.TaxRate,
            TaxJurisdiction = line.TaxJurisdiction,
            TaxVatCategory = line.TaxVatCategory?.ToString(),
            TaxIsInclusive = line.TaxIsInclusive,
            TaxRoundingMethod = line.TaxRoundingMethod?.ToString(),
            TaxAmount = line.TaxAmount,
        };
    }
}
    