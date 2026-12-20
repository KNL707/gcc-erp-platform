using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

// ── SetCustomerParentCommand (SLS-16b) ────────────────────────────────────────

[Permission("Customer:Manage")]
public sealed record SetCustomerParentCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CustomerId,
    Guid? ParentCustomerId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class SetCustomerParentHandler(
    ICustomerRepository customerRepository) : IRequestHandler<SetCustomerParentCommand, Unit>
{
    public async Task<Unit> Handle(SetCustomerParentCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var customer = await customerRepository.FindByIdAsync(new CustomerId(command.CustomerId), tenantId, ct)
            ?? throw new SalesDomainException($"Customer '{command.CustomerId}' not found.");

        HashSet<Guid>? ancestors = null;
        if (command.ParentCustomerId is { } parentId && parentId != Guid.Empty)
        {
            var parent = await customerRepository.FindByIdAsync(new CustomerId(parentId), tenantId, ct)
                ?? throw new SalesDomainException($"Parent customer '{parentId}' not found.");

            ancestors = new HashSet<Guid> { parentId };
            var currentParentId = parent.ParentCustomerId;
            var guard = 0;
            while (currentParentId is not null && guard++ < 50)
            {
                if (!ancestors.Add(currentParentId.Value))
                    break;
                var next = await customerRepository.FindByIdAsync(new CustomerId(currentParentId.Value), tenantId, ct);
                currentParentId = next?.ParentCustomerId;
            }
        }

        customer.SetParent(command.ParentCustomerId, ancestors);
        await customerRepository.UpdateAsync(customer, ct);
        return Unit.Value;
    }
}

// ── SetCustomerCommercialBlocksCommand (SLS-16b / Rule 5.60) ──────────────────

[Permission("Customer:Manage")]
public sealed record SetCustomerCommercialBlocksCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CustomerId,
    bool OrderBlock,
    bool DeliveryBlock,
    bool BillingBlock,
    string? Reason = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class SetCustomerCommercialBlocksHandler(
    ICustomerRepository customerRepository) : IRequestHandler<SetCustomerCommercialBlocksCommand, Unit>
{
    public async Task<Unit> Handle(SetCustomerCommercialBlocksCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var customer = await customerRepository.FindByIdAsync(new CustomerId(command.CustomerId), tenantId, ct)
            ?? throw new SalesDomainException($"Customer '{command.CustomerId}' not found.");

        customer.SetCommercialBlocks(
            command.OrderBlock,
            command.DeliveryBlock,
            command.BillingBlock,
            command.Reason);

        await customerRepository.UpdateAsync(customer, ct);
        return Unit.Value;
    }
}

// ── ClearCustomerCommercialBlocksCommand ──────────────────────────────────────

[Permission("Customer:Manage")]
public sealed record ClearCustomerCommercialBlocksCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CustomerId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ClearCustomerCommercialBlocksHandler(
    ICustomerRepository customerRepository) : IRequestHandler<ClearCustomerCommercialBlocksCommand, Unit>
{
    public async Task<Unit> Handle(ClearCustomerCommercialBlocksCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var customer = await customerRepository.FindByIdAsync(new CustomerId(command.CustomerId), tenantId, ct)
            ?? throw new SalesDomainException($"Customer '{command.CustomerId}' not found.");

        customer.ClearCommercialBlocks();
        await customerRepository.UpdateAsync(customer, ct);
        return Unit.Value;
    }
}
