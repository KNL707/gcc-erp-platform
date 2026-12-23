using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.DomainEvents;
using IESEnterprise.SalesManagement.Domain.Entities;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MassTransit;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

/// <summary>
/// CM-10 — explicit Account → Customer promotion (Sales-owned payload).
/// Idempotent on SourceCrmAccountId. Applies tenant defaults (CM-12); seeds tax (CM-6).
/// </summary>
[Permission("Customer:Create")]
public sealed record PromoteAccountToCustomerCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SourceCrmAccountId,
    string LegalName,
    string? TradingName = null,
    string? LegalNameAr = null,
    string? TaxRegistrationNumber = null,
    string? DefaultCurrencyCode = null,
    string? PaymentTerms = null,
    Guid? DefaultPriceBookId = null,
    Guid? DefaultPaymentTermId = null,
    Guid? ActorUserId = null,
    string? PreferredLanguage = null,
    string? CreditClassCode = null,
    string? SalesChannelCode = null,
    TaxJurisdiction TaxJurisdiction = TaxJurisdiction.UAE) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class PromoteAccountToCustomerHandler(
    ICustomerRepository customerRepository,
    CustomerNumberAllocator numberAllocator,
    ISalesTenantSettingsRepository tenantSettings,
    ICustomerTaxRegistrationRepository taxRegistrations,
    IBus bus) : IRequestHandler<PromoteAccountToCustomerCommand, Guid>
{
    public async Task<Guid> Handle(PromoteAccountToCustomerCommand command, CancellationToken ct)
    {
        if (command.SourceCrmAccountId == Guid.Empty)
            throw new SalesDomainException("SourceCrmAccountId is required for promotion.");
        if (string.IsNullOrWhiteSpace(command.LegalName))
            throw new SalesDomainException("LegalName is required for promotion.");

        var tenantId = new TenantId(command.TenantId);

        var existing = await customerRepository.FindBySourceCrmAccountIdAsync(
            command.SourceCrmAccountId, tenantId, ct);
        if (existing is not null)
            return existing.Id.Value;

        var settings = await tenantSettings.FindByTenantAsync(tenantId, ct);

        var currency = !string.IsNullOrWhiteSpace(command.DefaultCurrencyCode)
            ? command.DefaultCurrencyCode
            : settings?.DefaultCurrencyCode;
        var paymentTermId = command.DefaultPaymentTermId ?? settings?.DefaultPaymentTermId;
        var priceBookId = command.DefaultPriceBookId ?? settings?.DefaultPriceBookId;
        var channel = !string.IsNullOrWhiteSpace(command.SalesChannelCode)
            ? command.SalesChannelCode
            : settings?.DefaultSalesChannelCode;
        var creditClass = !string.IsNullOrWhiteSpace(command.CreditClassCode)
            ? command.CreditClassCode
            : settings?.DefaultCreditClassCode;

        var number = await numberAllocator.AllocateAsync(
            command.TenantId,
            command.BusinessUnitId,
            explicitNumber: null,
            fallbackKey: command.SourceCrmAccountId.ToString("N")[..8],
            ct);

        var customer = Customer.CreateFromCrmAccount(
            tenantId,
            command.BusinessUnitId,
            number,
            command.SourceCrmAccountId,
            command.LegalName.Trim(),
            command.TradingName);

        customer.UpdateProfile(
            command.LegalName.Trim(),
            command.TradingName,
            creditLimit: null,
            paymentTerms: command.PaymentTerms,
            taxRegistrationNumber: command.TaxRegistrationNumber,
            defaultCurrencyCode: currency,
            legalNameAr: command.LegalNameAr,
            preferredLanguage: command.PreferredLanguage);

        customer.SetCommercialDefaults(
            defaultPaymentTermId: paymentTermId,
            defaultPriceBookId: priceBookId,
            freightTerms: settings?.DefaultFreightTerms,
            incoterm: settings?.DefaultIncoterm,
            incotermPlace: null,
            allowPartialShipment: settings?.AllowPartialShipmentDefault,
            invoiceDeliveryMethod: null,
            salesChannelCode: channel);

        if (!string.IsNullOrWhiteSpace(creditClass))
            customer.SetCreditClass(creditClass);

        if (settings is not null)
        {
            customer.SetRisk(settings.DefaultRiskCategory);
            customer.SetVatTreatment(settings.DefaultVatTreatment);
            if (settings.DefaultOverLimitTolerancePercent is { } tol)
                customer.SetCreditLimit(null, tol);
        }

        customer.SeedLegacyTaxRegistrationNumber(command.TaxRegistrationNumber);
        customer.RaisePromotedFromAccount();

        var promotedEvt = customer.DomainEvents.OfType<CustomerPromotedFromAccount>().FirstOrDefault();

        await customerRepository.AddAsync(customer, ct);

        if (!string.IsNullOrWhiteSpace(command.TaxRegistrationNumber))
        {
            try
            {
                var reg = CustomerTaxRegistration.Create(
                    tenantId,
                    customer.Id,
                    command.TaxJurisdiction,
                    TaxRegistrationKind.VatTrn,
                    command.TaxRegistrationNumber.Trim());
                await taxRegistrations.AddAsync(reg, ct);
            }
            catch (SalesDomainException)
            {
                // keep promotion if TRN format rejected
            }
        }

        if (promotedEvt is not null)
            await bus.Publish(promotedEvt, ct);

        return customer.Id.Value;
    }
}
