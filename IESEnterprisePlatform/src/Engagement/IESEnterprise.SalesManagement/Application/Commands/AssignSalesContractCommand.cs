using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Commands;

/// <summary>SLS-23 — link a Draft sales order to a contract for call-off.</summary>
[Permission("SalesOrder:Manage")]
public sealed record AssignSalesContractCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SalesOrderId,
    Guid SalesContractId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AssignSalesContractHandler(
    ISalesOrderRepository salesOrderRepository,
    SalesDbContext db) : ICommandHandler<AssignSalesContractCommand>
{
    public async Task<Unit> Handle(AssignSalesContractCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var order = await salesOrderRepository.FindByIdAsync(
            new SalesOrderId(command.SalesOrderId), tenantId, ct)
            ?? throw new SalesDomainException($"SalesOrder '{command.SalesOrderId}' not found.");

        if (order.BusinessUnitId != command.BusinessUnitId)
            throw new SalesDomainException("SalesOrder does not belong to the requested business unit.");

        var contract = await db.SalesContracts.AsNoTracking()
            .FirstOrDefaultAsync(c =>
                c.Id == new SalesContractId(command.SalesContractId)
                && EF.Property<TenantId>(c, "TenantId") == tenantId, ct)
            ?? throw new SalesDomainException($"Contract '{command.SalesContractId}' not found.");

        if (contract.BusinessUnitId != command.BusinessUnitId)
            throw new SalesDomainException("Contract does not belong to the requested business unit.");

        if (contract.Status is SalesContractStatus.Cancelled or SalesContractStatus.Expired)
            throw new SalesDomainException($"Cannot link order to a {contract.Status} contract.");

        order.AssignSalesContract(command.SalesContractId);
        await salesOrderRepository.UpdateAsync(order, ct);
        return Unit.Value;
    }
}
