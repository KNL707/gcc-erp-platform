using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Commands;

public sealed record ContractLineInput(
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    Guid? ProductId = null);

[Permission("Contract:Create")]
public sealed record CreateSalesContractCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CustomerId,
    string CurrencyCode,
    IReadOnlyList<ContractLineInput>? Lines = null,
    Guid? SourceQuoteId = null,
    DateOnly? EffectiveDate = null,
    DateOnly? ExpiryDate = null,
    string? Notes = null,
    string? ExplicitContractNumber = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateSalesContractHandler(
    SalesDbContext db,
    ContractNumberAllocator numbers) : IRequestHandler<CreateSalesContractCommand, Guid>
{
    public async Task<Guid> Handle(CreateSalesContractCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var customerId = new CustomerId(command.CustomerId);
        var customerOk = await db.Customers.AnyAsync(
            c => c.Id == customerId
              && EF.Property<TenantId>(c, "TenantId") == tenantId, ct);
        if (!customerOk)
            throw new SalesDomainException($"Customer '{command.CustomerId}' not found.");

        var number = await numbers.AllocateAsync(
            command.TenantId,
            command.BusinessUnitId,
            command.ExplicitContractNumber,
            fallbackKey: command.CustomerId.ToString("N")[..8],
            ct);

        SalesContract contract;
        if (command.SourceQuoteId is { } quoteId)
        {
            var lines = (command.Lines ?? Array.Empty<ContractLineInput>())
                .Select(l => (l.Description, l.Quantity, l.UnitPrice, l.ProductId));
            contract = SalesContract.CreateFromQuote(
                tenantId, command.BusinessUnitId, number, command.CustomerId, quoteId,
                command.CurrencyCode, lines, command.EffectiveDate, command.ExpiryDate, command.Notes);
        }
        else
        {
            contract = SalesContract.CreateStandalone(
                tenantId, command.BusinessUnitId, number, command.CustomerId,
                command.CurrencyCode, command.EffectiveDate, command.ExpiryDate, command.Notes);
            if (command.Lines is { Count: > 0 })
            {
                foreach (var l in command.Lines)
                    contract.AddLine(l.Description, l.Quantity, l.UnitPrice, l.ProductId);
            }
        }

        await db.SalesContracts.AddAsync(contract, ct);
        await db.SaveChangesAsync(ct);
        return contract.Id.Value;
    }
}

[Permission("Contract:Manage")]
public sealed record ActivateSalesContractCommand(
    Guid TenantId, Guid BusinessUnitId, Guid ContractId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ActivateSalesContractHandler(SalesDbContext db)
    : IRequestHandler<ActivateSalesContractCommand, Unit>
{
    public async Task<Unit> Handle(ActivateSalesContractCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var id = new SalesContractId(command.ContractId);
        var contract = await db.SalesContracts
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(
                c => c.Id == id
                  && EF.Property<TenantId>(c, "TenantId") == tenantId
                  && c.BusinessUnitId == command.BusinessUnitId, ct)
            ?? throw new SalesDomainException($"Contract '{command.ContractId}' not found.");

        contract.Activate();
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}

[Permission("Contract:Manage")]
public sealed record CancelSalesContractCommand(
    Guid TenantId, Guid BusinessUnitId, Guid ContractId, string? Reason = null)
    : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CancelSalesContractHandler(SalesDbContext db)
    : IRequestHandler<CancelSalesContractCommand, Unit>
{
    public async Task<Unit> Handle(CancelSalesContractCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var id = new SalesContractId(command.ContractId);
        var contract = await db.SalesContracts.FirstOrDefaultAsync(
            c => c.Id == id
              && EF.Property<TenantId>(c, "TenantId") == tenantId
              && c.BusinessUnitId == command.BusinessUnitId, ct)
            ?? throw new SalesDomainException($"Contract '{command.ContractId}' not found.");

        contract.Cancel(command.Reason);
        await db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
