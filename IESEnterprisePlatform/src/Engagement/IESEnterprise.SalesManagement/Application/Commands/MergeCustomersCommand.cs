using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

/// <summary>SLS-17b — merge loser Customer into survivor; commercial FKs re-pointed by consumer.</summary>
[Permission("Customer:Manage")]
public sealed record MergeCustomersCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SurvivorCustomerId,
    Guid LoserCustomerId,
    string? ResolvedLegalName = null,
    string? ResolvedTradingName = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class MergeCustomersCommandHandler(
    ICustomerRepository customerRepository) : IRequestHandler<MergeCustomersCommand, Unit>
{
    public async Task<Unit> Handle(MergeCustomersCommand command, CancellationToken ct)
    {
        if (command.SurvivorCustomerId == command.LoserCustomerId)
            throw new SalesDomainException("Survivor and loser must be different customers.");

        var tenantId = new TenantId(command.TenantId);
        var survivor = await customerRepository.FindByIdAsync(new CustomerId(command.SurvivorCustomerId), tenantId, ct)
            ?? throw new SalesDomainException($"Survivor customer '{command.SurvivorCustomerId}' not found.");
        var loser = await customerRepository.FindByIdAsync(new CustomerId(command.LoserCustomerId), tenantId, ct)
            ?? throw new SalesDomainException($"Loser customer '{command.LoserCustomerId}' not found.");

        if (survivor.BusinessUnitId != command.BusinessUnitId || loser.BusinessUnitId != command.BusinessUnitId)
            throw new SalesDomainException("Both customers must belong to the requested business unit.");

        if (survivor.Status == CustomerStatus.Merged)
            throw new SalesDomainException("Survivor has already been merged and cannot accept further merges.");
        if (loser.Status == CustomerStatus.Merged || loser.MergedIntoCustomerId is not null)
            throw new SalesDomainException("Loser has already been merged.");

        if (!string.IsNullOrWhiteSpace(command.ResolvedLegalName) || command.ResolvedTradingName is not null)
        {
            survivor.UpdateProfile(
                string.IsNullOrWhiteSpace(command.ResolvedLegalName) ? survivor.LegalName : command.ResolvedLegalName.Trim(),
                command.ResolvedTradingName ?? survivor.TradingName,
                survivor.CreditLimit,
                survivor.PaymentTerms,
                survivor.TaxRegistrationNumber,
                survivor.DefaultCurrencyCode);
            await customerRepository.UpdateAsync(survivor, ct);
        }

        loser.MarkMergedInto(survivor.Id.Value, survivor.LegalName);
        await customerRepository.UpdateAsync(loser, ct);

        return Unit.Value;
    }
}
