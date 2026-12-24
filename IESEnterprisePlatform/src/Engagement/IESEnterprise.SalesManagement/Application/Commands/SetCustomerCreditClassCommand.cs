using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

[Permission("Customer:ManageCredit")]
public sealed record SetCustomerCreditClassCommand(
    Guid TenantId,
    Guid CustomerId,
    string? CreditClassCode) : IRequest;

public sealed class SetCustomerCreditClassHandler(ICustomerRepository customers)
    : IRequestHandler<SetCustomerCreditClassCommand>
{
    public async Task Handle(SetCustomerCreditClassCommand request, CancellationToken ct)
    {
        var customer = await customers.FindByIdAsync(
            new CustomerId(request.CustomerId), new TenantId(request.TenantId), ct)
            ?? throw new SalesDomainException($"Customer '{request.CustomerId}' not found.");
        customer.SetCreditClass(request.CreditClassCode);
        await customers.UpdateAsync(customer, ct);
    }
}
