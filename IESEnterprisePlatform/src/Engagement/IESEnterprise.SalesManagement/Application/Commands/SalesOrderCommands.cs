using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

/// <summary>
/// Creates a Draft SalesOrder from an Accepted Quote (SLS-06 / ADR-023).
/// OrderNumber optional — blank reserves via DocumentType.SalesOrder (SLS-10c).
/// Idempotent: if a SalesOrder already exists for the quote, returns success (SLS-08a).
/// </summary>
[Permission("SalesOrder:Create")]
public sealed record CreateSalesOrderFromAcceptedQuoteCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId,
    string? OrderNumber,
    string? BuyerTaxRegistrationNumber,
    Guid ActorUserId,
    string? ActorDisplayName = null) : ICommand, IBusinessUnitScoped;

internal sealed class CreateSalesOrderFromAcceptedQuoteCommandHandler(
    IQuoteRepository quoteRepository,
    ISalesOrderRepository salesOrderRepository,
    SalesOrderNumberAllocator numberAllocator)
    : ICommandHandler<CreateSalesOrderFromAcceptedQuoteCommand>
{
    public async Task<Unit> Handle(
        CreateSalesOrderFromAcceptedQuoteCommand command,
        CancellationToken ct)
    {
        await SalesOrderFromAcceptedQuoteCreator.CreateAsync(
            quoteRepository,
            salesOrderRepository,
            numberAllocator,
            command.TenantId,
            command.BusinessUnitId,
            command.QuoteId,
            command.OrderNumber,
            command.BuyerTaxRegistrationNumber,
            ct);
        return Unit.Value;
    }
}

/// <summary>
/// System path used by ApproveQuoteHandler (SLS-08a). No SalesOrder:Create permission —
/// runs under Quote:Approve authority so approvers are not coupled to order permissions.
/// Idempotent: existing order for the quote is a no-op.
/// </summary>
public sealed record SystemCreateSalesOrderFromAcceptedQuoteCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid QuoteId,
    string? OrderNumber,
    string? BuyerTaxRegistrationNumber,
    Guid ActorUserId) : ISystemCommand;

internal sealed class SystemCreateSalesOrderFromAcceptedQuoteHandler(
    IQuoteRepository quoteRepository,
    ISalesOrderRepository salesOrderRepository,
    SalesOrderNumberAllocator numberAllocator)
    : IRequestHandler<SystemCreateSalesOrderFromAcceptedQuoteCommand, Unit>
{
    public async Task<Unit> Handle(
        SystemCreateSalesOrderFromAcceptedQuoteCommand command,
        CancellationToken ct)
    {
        await SalesOrderFromAcceptedQuoteCreator.CreateAsync(
            quoteRepository,
            salesOrderRepository,
            numberAllocator,
            command.TenantId,
            command.BusinessUnitId,
            command.QuoteId,
            command.OrderNumber,
            command.BuyerTaxRegistrationNumber,
            ct);
        return Unit.Value;
    }
}

/// <summary>Shared create logic for permissioned and system commands (SLS-08a / SLS-10c).</summary>
internal static class SalesOrderFromAcceptedQuoteCreator
{
    internal static async Task CreateAsync(
        IQuoteRepository quoteRepository,
        ISalesOrderRepository salesOrderRepository,
        SalesOrderNumberAllocator numberAllocator,
        Guid tenantIdValue,
        Guid businessUnitId,
        Guid quoteIdValue,
        string? orderNumber,
        string? buyerTaxRegistrationNumber,
        CancellationToken ct)
    {
        var tenantId = new TenantId(tenantIdValue);

        var existing = await salesOrderRepository.FindBySourceQuoteIdAsync(quoteIdValue, tenantId, ct);
        if (existing is not null)
            return; // idempotent — already created for this quote

        var quote = await quoteRepository.FindByIdAsync(new QuoteId(quoteIdValue), tenantId, ct)
            ?? throw new SalesDomainException($"Quote '{quoteIdValue}' not found.");

        if (quote.BusinessUnitId != businessUnitId)
            throw new SalesDomainException("Quote does not belong to the requested business unit.");

        var resolvedNumber = await numberAllocator.AllocateAsync(
            tenantIdValue,
            businessUnitId,
            orderNumber,
            fallbackKey: quote.QuoteNumber,
            ct);

        var order = SalesOrder.CreateFromAcceptedQuote(
            quote,
            resolvedNumber,
            buyerTaxRegistrationNumber);

        await salesOrderRepository.AddAsync(order, ct);
    }
}

/// <summary>
/// Confirms a Draft SalesOrder and raises SalesOrderConfirmed (commission consumer later).
/// SLS-16b / Rule 5.60 — when CustomerId is set, commercial blocks are enforced.
/// CM-5 — CreditHold blocks confirm independently of Order/Delivery/Billing blocks.
/// </summary>
[Permission("SalesOrder:Confirm")]
public sealed record ConfirmSalesOrderCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SalesOrderId,
    Guid ActorUserId,
    string? ActorDisplayName = null) : ICommand, IBusinessUnitScoped;

internal sealed class ConfirmSalesOrderCommandHandler(
    ISalesOrderRepository salesOrderRepository,
    ICustomerRepository customerRepository,
    ContractCallOffService callOff) : ICommandHandler<ConfirmSalesOrderCommand>
{
    public async Task<Unit> Handle(ConfirmSalesOrderCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var order = await salesOrderRepository.FindByIdAsync(new SalesOrderId(command.SalesOrderId), tenantId, ct)
            ?? throw new SalesDomainException($"SalesOrder '{command.SalesOrderId}' not found.");

        if (order.BusinessUnitId != command.BusinessUnitId)
            throw new SalesDomainException("SalesOrder does not belong to the requested business unit.");

        // Rule 5.60 + CM-5 — commercial blocks and credit hold when Customer is linked
        if (order.CustomerId is { } customerId && customerId != Guid.Empty)
        {
            var customer = await customerRepository.FindByIdAsync(new CustomerId(customerId), tenantId, ct)
                ?? throw new SalesDomainException($"Customer '{customerId}' linked to order was not found.");
            customer.EnsureNotBlockedForConfirm();
            customer.EnsureNotOnCreditHoldForConfirm(); // CM-5
        }

        // SLS-23 — consume contract call-off before confirming order
        if (order.SalesContractId is { } contractId && contractId != Guid.Empty
            && order.GrandTotal > 0m)
        {
            await callOff.EnsureCanConsumeAsync(
                command.TenantId, contractId, order.GrandTotal, ct: ct);
            await callOff.PostConsumeAsync(
                command.TenantId, contractId, order.Id.Value, order.GrandTotal, ct: ct);
        }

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
    ISalesOrderRepository salesOrderRepository,
    ContractCallOffService callOff) : ICommandHandler<CancelSalesOrderCommand>
{
    public async Task<Unit> Handle(CancelSalesOrderCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var order = await salesOrderRepository.FindByIdAsync(new SalesOrderId(command.SalesOrderId), tenantId, ct)
            ?? throw new SalesDomainException($"SalesOrder '{command.SalesOrderId}' not found.");

        if (order.BusinessUnitId != command.BusinessUnitId)
            throw new SalesDomainException("SalesOrder does not belong to the requested business unit.");

        // SLS-23 — capture confirmed status before cancelling, then release call-off
        var wasConfirmed = order.Status == SalesOrderStatus.Confirmed;
        order.Cancel(command.Reason);
        if (wasConfirmed && order.SalesContractId is { } cid && cid != Guid.Empty)
        {
            await callOff.PostReleaseAsync(command.TenantId, cid, order.Id.Value, ct);
        }

        await salesOrderRepository.UpdateAsync(order, ct);
        return Unit.Value;
    }
}
