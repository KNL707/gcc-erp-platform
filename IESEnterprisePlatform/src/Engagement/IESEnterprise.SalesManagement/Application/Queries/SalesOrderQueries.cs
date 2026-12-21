using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Queries;

[Permission("SalesOrder:Read")]
public sealed record GetSalesOrderDetailQuery(
    Guid TenantId,
    Guid SalesOrderId) : IRequest<SalesOrderDetailDto?>;

public sealed record SalesOrderLineDto(
    Guid Id,
    string Description,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal,
    Guid? ProductId,
    decimal? TaxRate,
    decimal? TaxAmount);

public sealed record SalesOrderDetailDto(
    Guid Id,
    string OrderNumber,
    string Status,
    Guid BusinessUnitId,
    Guid? SourceQuoteId,
    Guid? AccountId,
    Guid? CustomerId,
    Guid? SalesContractId,
    Guid? SalesRepUserId,
    string? BuyerTaxRegistrationNumber,
    string? BaseCurrencyCode,
    decimal? ExchangeRate,
    decimal Subtotal,
    decimal TotalTax,
    decimal GrandTotal,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ConfirmedAt,
    IReadOnlyList<SalesOrderLineDto> Lines);

internal sealed class GetSalesOrderDetailQueryHandler(
    ISalesOrderRepository salesOrderRepository)
    : IRequestHandler<GetSalesOrderDetailQuery, SalesOrderDetailDto?>
{
    public async Task<SalesOrderDetailDto?> Handle(GetSalesOrderDetailQuery query, CancellationToken ct)
    {
        var order = await salesOrderRepository.FindByIdAsync(
            new SalesOrderId(query.SalesOrderId),
            new TenantId(query.TenantId),
            ct);

        if (order is null) return null;

        return new SalesOrderDetailDto(
            order.Id.Value,
            order.OrderNumber,
            order.Status.ToString(),
            order.BusinessUnitId,
            order.SourceQuoteId,
            order.AccountId,
            order.CustomerId,
            order.SalesContractId,
            order.SalesRepUserId,
            order.BuyerTaxRegistrationNumber,
            order.BaseCurrencyCode,
            order.ExchangeRate,
            order.Subtotal,
            order.TotalTax,
            order.GrandTotal,
            order.CreatedAt,
            order.ConfirmedAt,
            order.Lines.Select(l => new SalesOrderLineDto(
                l.Id,
                l.Description,
                l.Quantity,
                l.UnitPrice,
                l.LineTotal,
                l.ProductId,
                l.TaxRate,
                l.TaxAmount)).ToList());
    }
}
