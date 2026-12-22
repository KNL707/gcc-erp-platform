using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

/// <summary>
/// CM-10 — explicit Account → Customer promotion (Sales-owned payload).
/// Idempotent on SourceCrmAccountId. API maps Account fields; no CRM project reference (ADR-029).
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
    string? PreferredLanguage = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class PromoteAccountToCustomerHandler(
    ICustomerRepository customerRepository,
    CustomerNumberAllocator numberAllocator) : IRequestHandler<PromoteAccountToCustomerCommand, Guid>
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
            defaultCurrencyCode: command.DefaultCurrencyCode,
            legalNameAr: command.LegalNameAr,
            preferredLanguage: command.PreferredLanguage);

        if (command.DefaultPriceBookId is not null || command.DefaultPaymentTermId is not null)
        {
            customer.SetCommercialDefaults(
                defaultPaymentTermId: command.DefaultPaymentTermId,
                defaultPriceBookId: command.DefaultPriceBookId,
                freightTerms: null,
                incoterm: null,
                incotermPlace: null,
                allowPartialShipment: null,
                invoiceDeliveryMethod: null,
                salesChannelCode: null);
        }

        customer.RaisePromotedFromAccount();
        await customerRepository.AddAsync(customer, ct);
        return customer.Id.Value;
    }
}
