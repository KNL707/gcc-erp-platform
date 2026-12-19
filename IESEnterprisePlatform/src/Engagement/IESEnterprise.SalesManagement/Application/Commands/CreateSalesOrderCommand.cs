using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

/// <summary>
/// Create a Draft SalesOrder independently of any quote (SLS-11 / SLS-15B-2 Customer).
/// </summary>
[Permission("SalesOrder:Create")]
public sealed record CreateSalesOrderCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string? OrderNumber,
    Guid? AccountId,
    Guid? ContactId,
    Guid? OpportunityId,
    Guid? SalesRepUserId,
    string? BaseCurrencyCode,
    string? BuyerTaxRegistrationNumber,
    IReadOnlyList<CreateSalesOrderLineRequest> Lines,
    Guid? CustomerId = null) : ICommand<Guid>, IBusinessUnitScoped;

public sealed record CreateSalesOrderLineRequest(
    string Description,
    int Quantity,
    decimal UnitPrice,
    Guid? ProductId = null,
    decimal? TaxAmount = null);

internal sealed class CreateSalesOrderCommandHandler(
    ISalesOrderRepository salesOrderRepository,
    SalesOrderNumberAllocator numberAllocator,
    CustomerFromCrmResolver customerResolver)
    : IRequestHandler<CreateSalesOrderCommand, Guid>
{
    public async Task<Guid> Handle(CreateSalesOrderCommand command, CancellationToken ct)
    {
        if (command.Lines is null || command.Lines.Count == 0)
            throw new SalesDomainException("At least one line is required.");

        var tenantId = new TenantId(command.TenantId);

        var orderNumber = await numberAllocator.AllocateAsync(
            command.TenantId,
            command.BusinessUnitId,
            command.OrderNumber,
            fallbackKey: Guid.NewGuid().ToString("N")[..8],
            ct);

        var customerId = command.CustomerId;
        if (customerId is null)
        {
            customerId = await customerResolver.ResolveOrCreateAsync(
                command.TenantId,
                command.BusinessUnitId,
                command.AccountId,
                legalNameHint: null,
                ct);
        }

        var lineInputs = command.Lines
            .Select(l => new StandaloneOrderLineInput(
                l.Description, l.Quantity, l.UnitPrice, l.ProductId, l.TaxAmount))
            .ToList();

        var order = SalesOrder.CreateStandalone(
            tenantId,
            command.BusinessUnitId,
            orderNumber,
            command.AccountId,
            command.ContactId,
            command.OpportunityId,
            command.SalesRepUserId,
            command.BaseCurrencyCode,
            command.BuyerTaxRegistrationNumber,
            lineInputs,
            customerId);

        await salesOrderRepository.AddAsync(order, ct);
        return order.Id.Value;
    }
}
