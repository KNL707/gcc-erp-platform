using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>CM-5 — commercial profile (credit, terms, order defaults). Additive to Customer core.</summary>
public sealed partial class Customer
{
    public bool CreditHold { get; private set; }
    public string? CreditHoldReason { get; private set; }
    public Guid? CreditHoldPlacedByUserId { get; private set; }
    public DateTimeOffset? CreditHoldPlacedAt { get; private set; }

    public string? CreditClassCode { get; private set; }
    public RiskCategory RiskCategory { get; private set; }
    public string? RiskReason { get; private set; }
    public decimal? OverLimitTolerancePercent { get; private set; }

    public Guid? DefaultPaymentTermId { get; private set; }
    public Guid? DefaultPriceBookId { get; private set; }
    public FreightTerms? FreightTerms { get; private set; }
    public Incoterm2020? Incoterm { get; private set; }
    public string? IncotermPlace { get; private set; }
    public bool AllowPartialShipment { get; private set; }
    public InvoiceDeliveryMethod? InvoiceDeliveryMethod { get; private set; }
    public string? SalesChannelCode { get; private set; }

    public void PlaceCreditHold(string reason, Guid placedByUserId)
    {
        EnsureEditable();
        if (string.IsNullOrWhiteSpace(reason))
            throw new SalesDomainException("Credit hold reason is required.");
        if (placedByUserId == Guid.Empty)
            throw new SalesDomainException("Credit hold placer is required.");

        CreditHold = true;
        CreditHoldReason = reason.Trim();
        CreditHoldPlacedByUserId = placedByUserId;
        CreditHoldPlacedAt = DateTimeOffset.UtcNow;
        Touch();

        RaiseDomainEvent(new CustomerCreditHoldPlaced(
            Id.Value, TenantId.Value, CustomerNumber, CreditHoldReason, placedByUserId, DateTimeOffset.UtcNow));
    }

    public void ReleaseCreditHold(Guid releasedByUserId)
    {
        EnsureEditable();
        if (!CreditHold) return;

        CreditHold = false;
        CreditHoldReason = null;
        CreditHoldPlacedByUserId = null;
        CreditHoldPlacedAt = null;
        Touch();

        RaiseDomainEvent(new CustomerCreditHoldReleased(
            Id.Value, TenantId.Value, CustomerNumber, releasedByUserId, DateTimeOffset.UtcNow));
    }

    public void SetCreditClass(string? creditClassCode)
    {
        EnsureEditable();
        CreditClassCode = string.IsNullOrWhiteSpace(creditClassCode)
            ? null
            : creditClassCode.Trim().ToUpperInvariant();
        Touch();
    }

    public void SetRisk(RiskCategory category, string? reason = null)
    {
        EnsureEditable();
        RiskCategory = category;
        RiskReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        Touch();
    }

    public decimal? SetCreditLimit(decimal? amount, decimal? overLimitTolerancePercent = null)
    {
        EnsureEditable();
        if (amount is { } a && a < 0)
            throw new SalesDomainException("Credit limit cannot be negative.");
        if (overLimitTolerancePercent is { } t && (t < 0 || t > 100))
            throw new SalesDomainException("Over-limit tolerance must be between 0 and 100.");

        var previous = CreditLimit;
        CreditLimit = amount;
        if (overLimitTolerancePercent is not null)
            OverLimitTolerancePercent = overLimitTolerancePercent;
        Touch();

        RaiseDomainEvent(new CustomerCreditLimitChanged(
            Id.Value, TenantId.Value, previous, amount, DateTimeOffset.UtcNow));
        return previous;
    }

    public void SetCommercialDefaults(
        Guid? defaultPaymentTermId,
        Guid? defaultPriceBookId,
        FreightTerms? freightTerms,
        Incoterm2020? incoterm,
        string? incotermPlace,
        bool? allowPartialShipment,
        InvoiceDeliveryMethod? invoiceDeliveryMethod,
        string? salesChannelCode = null)
    {
        EnsureEditable();
        DefaultPaymentTermId = defaultPaymentTermId == Guid.Empty ? null : defaultPaymentTermId;
        DefaultPriceBookId = defaultPriceBookId == Guid.Empty ? null : defaultPriceBookId;
        FreightTerms = freightTerms;
        Incoterm = incoterm;
        IncotermPlace = string.IsNullOrWhiteSpace(incotermPlace) ? null : incotermPlace.Trim();
        if (allowPartialShipment is not null)
            AllowPartialShipment = allowPartialShipment.Value;
        InvoiceDeliveryMethod = invoiceDeliveryMethod;
        if (salesChannelCode is not null)
            SalesChannelCode = string.IsNullOrWhiteSpace(salesChannelCode)
                ? null
                : salesChannelCode.Trim().ToUpperInvariant();
        Touch();

        RaiseDomainEvent(new CustomerCommercialTermsChanged(
            Id.Value, TenantId.Value, DateTimeOffset.UtcNow));
    }

    public void EnsureNotOnCreditHoldForConfirm()
    {
        if (CreditHold)
            throw new SalesDomainException(
                $"Customer '{CustomerNumber}' is on credit hold and cannot confirm orders." +
                (CreditHoldReason is { } r ? $" Reason: {r}" : ""));
    }

    public bool IsCreditOrCommerciallyBlocked =>
        CreditHold || IsCommerciallyBlocked;
}
