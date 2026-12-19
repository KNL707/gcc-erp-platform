using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;

namespace IESEnterprise.SalesManagement.Domain.Aggregates;

/// <summary>SLS-11 — create SalesOrder without a source quote.</summary>
public sealed partial class SalesOrder
{
    /// <summary>
    /// Independent commercial order (no SourceQuoteId). At least one line required.
    /// </summary>
    public static SalesOrder CreateStandalone(
        TenantId tenantId,
        Guid businessUnitId,
        string orderNumber,
        Guid? accountId,
        Guid? contactId,
        Guid? opportunityId,
        Guid? salesRepUserId,
        string? baseCurrencyCode,
        string? buyerTaxRegistrationNumber,
        IReadOnlyList<StandaloneOrderLineInput> lines,
        Guid? customerId = null)
    {
        if (businessUnitId == Guid.Empty)
            throw new ArgumentException("BusinessUnitId is required.", nameof(businessUnitId));
        if (string.IsNullOrWhiteSpace(orderNumber))
            throw new ArgumentException("Order number is required.", nameof(orderNumber));
        if (lines is null || lines.Count == 0)
            throw new SalesDomainException("Standalone SalesOrder requires at least one line.");

        var order = new SalesOrder(
            SalesOrderId.New(),
            tenantId,
            businessUnitId,
            orderNumber.Trim(),
            sourceQuoteId: null,
            opportunityId,
            accountId,
            contactId,
            salesRepUserId,
            buyerTaxRegistrationNumber,
            string.IsNullOrWhiteSpace(baseCurrencyCode) ? null : baseCurrencyCode.Trim().ToUpperInvariant(),
            exchangeRate: null,
            customerId: customerId);

        foreach (var line in lines)
        {
            order._lines.Add(SalesOrderLine.CreateManual(
                line.Description,
                line.Quantity,
                line.UnitPrice,
                line.ProductId,
                line.TaxAmount));
        }

        return order;
    }
}

/// <summary>Input for <see cref="SalesOrder.CreateStandalone"/>.</summary>
public sealed record StandaloneOrderLineInput(
    string Description,
    int Quantity,
    decimal UnitPrice,
    Guid? ProductId = null,
    decimal? TaxAmount = null);

public sealed partial class SalesOrderLine
{
    internal static SalesOrderLine CreateManual(
        string description,
        int quantity,
        decimal unitPrice,
        Guid? productId,
        decimal? taxAmount)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Line description is required.", nameof(description));
        if (quantity < 1)
            throw new ArgumentException("Quantity must be at least 1.", nameof(quantity));
        if (unitPrice < 0)
            throw new ArgumentException("Unit price cannot be negative.", nameof(unitPrice));

        return new SalesOrderLine
        {
            Description = description.Trim(),
            Quantity = quantity,
            UnitPrice = unitPrice,
            ProductId = productId,
            TaxAmount = taxAmount
        };
    }
}
