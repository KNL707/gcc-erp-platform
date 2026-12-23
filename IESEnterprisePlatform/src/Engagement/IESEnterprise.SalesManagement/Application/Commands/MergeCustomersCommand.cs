using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MassTransit;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

/// <summary>
/// CM-11 / SLS-17b — merge loser Customer into survivor (golden record).
/// Profile fields follow explicit resolve or survivorship defaults; commercial FKs
/// are re-pointed by CustomerMerged consumers (never hard-delete).
/// </summary>
[Permission("Customer:Merge")]
public sealed record MergeCustomersCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SurvivorCustomerId,
    Guid LoserCustomerId,
    string? ResolvedLegalName = null,
    string? ResolvedTradingName = null,
    string? ResolvedLegalNameAr = null,
    string? ResolvedPreferredLanguage = null,
    decimal? ResolvedCreditLimit = null,
    string? ResolvedPaymentTerms = null,
    string? ResolvedTaxRegistrationNumber = null,
    string? ResolvedDefaultCurrencyCode = null,
    bool InheritCreditHoldFromLoser = true,
    bool MergeCommercialBlocksOr = true,
    Guid ActorUserId = default) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class MergeCustomersCommandHandler(
    ICustomerRepository customerRepository,
    IBus bus) : IRequestHandler<MergeCustomersCommand, Unit>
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

        if (survivor.Status == CustomerStatus.Merged || survivor.MergedIntoCustomerId is not null)
            throw new SalesDomainException("Survivor has already been merged and cannot accept further merges.");
        if (loser.Status == CustomerStatus.Merged || loser.MergedIntoCustomerId is not null)
            throw new SalesDomainException("Loser has already been merged.");

        if (survivor.ParentCustomerId == loser.Id.Value)
            throw new SalesDomainException(
                "Survivor is a child of the loser. Re-parent the survivor first, then merge.");

        var legalName = !string.IsNullOrWhiteSpace(command.ResolvedLegalName)
            ? command.ResolvedLegalName.Trim()
            : survivor.LegalName;
        var tradingName = command.ResolvedTradingName is not null
            ? (string.IsNullOrWhiteSpace(command.ResolvedTradingName) ? null : command.ResolvedTradingName.Trim())
            : survivor.TradingName ?? loser.TradingName;
        var legalNameAr = command.ResolvedLegalNameAr is not null
            ? (string.IsNullOrWhiteSpace(command.ResolvedLegalNameAr) ? null : command.ResolvedLegalNameAr.Trim())
            : survivor.LegalNameAr ?? loser.LegalNameAr;
        var preferredLanguage = command.ResolvedPreferredLanguage is not null
            ? command.ResolvedPreferredLanguage
            : survivor.PreferredLanguage ?? loser.PreferredLanguage;

        var creditLimit = command.ResolvedCreditLimit
            ?? MaxNullable(survivor.CreditLimit, loser.CreditLimit);

        var paymentTerms = !string.IsNullOrWhiteSpace(command.ResolvedPaymentTerms)
            ? command.ResolvedPaymentTerms.Trim()
            : survivor.PaymentTerms ?? loser.PaymentTerms;
        var taxReg = !string.IsNullOrWhiteSpace(command.ResolvedTaxRegistrationNumber)
            ? command.ResolvedTaxRegistrationNumber.Trim()
            : survivor.TaxRegistrationNumber ?? loser.TaxRegistrationNumber;
        var currency = !string.IsNullOrWhiteSpace(command.ResolvedDefaultCurrencyCode)
            ? command.ResolvedDefaultCurrencyCode.Trim().ToUpperInvariant()
            : survivor.DefaultCurrencyCode ?? loser.DefaultCurrencyCode;

        survivor.UpdateProfile(
            legalName,
            tradingName,
            creditLimit,
            paymentTerms,
            taxReg,
            currency,
            legalNameAr,
            preferredLanguage);

        if (command.MergeCommercialBlocksOr)
        {
            survivor.SetCommercialBlocks(
                survivor.OrderBlock || loser.OrderBlock,
                survivor.DeliveryBlock || loser.DeliveryBlock,
                survivor.BillingBlock || loser.BillingBlock,
                survivor.CommercialBlockReason ?? loser.CommercialBlockReason);
        }

        if (command.InheritCreditHoldFromLoser && loser.CreditHold && !survivor.CreditHold)
        {
            var reason = loser.CreditHoldReason ?? "Inherited from merged customer.";
            var by = command.ActorUserId != Guid.Empty
                ? command.ActorUserId
                : (loser.CreditHoldPlacedByUserId ?? Guid.Empty);
            if (by != Guid.Empty)
                survivor.PlaceCreditHold(reason, by);
        }

        survivor.SetCommercialDefaults(
            survivor.DefaultPaymentTermId ?? loser.DefaultPaymentTermId,
            survivor.DefaultPriceBookId ?? loser.DefaultPriceBookId,
            survivor.FreightTerms ?? loser.FreightTerms,
            survivor.Incoterm ?? loser.Incoterm,
            survivor.IncotermPlace ?? loser.IncotermPlace,
            survivor.AllowPartialShipment || loser.AllowPartialShipment,
            survivor.InvoiceDeliveryMethod ?? loser.InvoiceDeliveryMethod,
            survivor.SalesChannelCode ?? loser.SalesChannelCode);

        if (survivor.VatTreatment == default && loser.VatTreatment != default)
            survivor.SetVatTreatment(loser.VatTreatment);

        await customerRepository.UpdateAsync(survivor, ct);

        loser.MarkMergedInto(survivor.Id.Value, survivor.LegalName);
        await customerRepository.UpdateAsync(loser, ct);

        var mergedEvent = loser.DomainEvents.OfType<CustomerMerged>().SingleOrDefault()
            ?? new CustomerMerged(
                loser.Id.Value,
                tenantId.Value,
                survivor.Id.Value,
                survivor.LegalName,
                DateTimeOffset.UtcNow);
        await bus.Publish(mergedEvent, ct);
        loser.ClearDomainEvents();

        return Unit.Value;
    }

    private static decimal? MaxNullable(decimal? a, decimal? b) =>
        (a, b) switch
        {
            (null, null) => null,
            (null, _) => b,
            (_, null) => a,
            _ => Math.Max(a!.Value, b!.Value)
        };
}
