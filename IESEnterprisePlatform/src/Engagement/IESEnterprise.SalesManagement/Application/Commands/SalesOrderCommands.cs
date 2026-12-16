using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

/// <summary>
/// Creates a Draft SalesOrder from an Accepted Quote (SLS-06 / ADR-023).
/// Order number is client-supplied until DocumentNumbering is wired (EnterpriseStructure).
/// </summary>
[Permission("SalesOrder:Create")]
public sealed record CreateSalesOrderFromAcceptedQuoteCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId,
    string OrderNumber,
    string? BuyerTaxRegistrationNumber,
    Guid ActorUserId,
    string? ActorDisplayName = null) : ICommand, IBusinessUnitScoped;

public sealed record CreateSalesOrderResult(Guid SalesOrderId, string OrderNumber, string Status);

internal sealed class CreateSalesOrderFromAcceptedQuoteCommandHandler(
    IQuoteRepository quoteRepository,
    ISalesOrderRepository salesOrderRepository)
    : ICommandHandler<CreateSalesOrderFromAcceptedQuoteCommand, CreateSalesOrderResult>
{
    public async Task<CreateSalesOrderResult> Handle(
        CreateSalesOrderFromAcceptedQuoteCommand command,
        CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        var existing = await salesOrderRepository.FindBySourceQuoteIdAsync(command.QuoteId, tenantId, ct);
        if (existing is not null)
            throw new SalesDomainException(
                $"SalesOrder already exists for Quote '{command.QuoteId}' ({existing.OrderNumber}).");

        var quote = await quoteRepository.FindByIdAsync(new QuoteId(command.QuoteId), tenantId, ct)
            ?? throw new SalesDomainException($"Quote '{command.QuoteId}' not found.");

        if (quote.BusinessUnitId != command.BusinessUnitId)
            throw new SalesDomainException("Quote does not belong to the requested business unit.");

        var order = SalesOrder.CreateFromAcceptedQuote(
            quote,
            command.OrderNumber,
            command.BuyerTaxRegistrationNumber);

        await salesOrderRepository.AddAsync(order, ct);

        return new CreateSalesOrderResult(order.Id.Value, order.OrderNumber, order.Status.ToString());
    }
}

/// <summary>Confirms a Draft SalesOrder and raises SalesOrderConfirmed (commission consumer later).</summary>
[Permission("SalesOrder:Confirm")]
public sealed record ConfirmSalesOrderCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SalesOrderId,
    Guid ActorUserId,
    string? ActorDisplayName = null) : ICommand, IBusinessUnitScoped;

internal sealed class ConfirmSalesOrderCommandHandler(
    ISalesOrderRepository salesOrderRepository) : ICommandHandler<ConfirmSalesOrderCommand>
{
    public async Task<Unit> Handle(ConfirmSalesOrderCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var order = await salesOrderRepository.FindByIdAsync(new SalesOrderId(command.SalesOrderId), tenantId, ct)
            ?? throw new SalesDomainException($"SalesOrder '{command.SalesOrderId}' not found.");

        if (order.BusinessUnitId != command.BusinessUnitId)
            throw new SalesDomainException("SalesOrder does not belong to the requested business unit.");

        order.Confirm();
        await salesOrderRepository.UpdateAsync(order, ct);
        return Unit.Value;
    }
}

/// <summary>Cancels order; if was Confirmed, raises SalesOrderCancelled for clawback consumer.</summary>
[Permission("SalesOrder:Cancel")]
public sealed record CancelSalesOrderCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SalesOrderId,
    string Reason,
    Guid ActorUserId,
    string? ActorDisplayName = null) : ICommand, IBusinessUnitScoped;

internal sealed class CancelSalesOrderCommandHandler(
    ISalesOrderRepository salesOrderRepository) : ICommandHandler<CancelSalesOrderCommand>
{
    public async Task<Unit> Handle(CancelSalesOrderCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var order = await salesOrderRepository.FindByIdAsync(new SalesOrderId(command.SalesOrderId), tenantId, ct)
            ?? throw new SalesDomainException($"SalesOrder '{command.SalesOrderId}' not found.");

        if (order.BusinessUnitId != command.BusinessUnitId)
            throw new SalesDomainException("SalesOrder does not belong to the requested business unit.");

        order.Cancel(command.Reason);
        await salesOrderRepository.UpdateAsync(order, ct);
        return Unit.Value;
    }
}
