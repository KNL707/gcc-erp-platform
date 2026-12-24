using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Queries;

public sealed record CustomerContactDto(
    Guid ContactId,
    string FullName,
    string? Email,
    string? Phone,
    bool IsPrimary,
    string Usage);

public sealed record CustomerAddressDto(
    Guid AddressId,
    string AddressType,
    string Line1,
    string? Line2,
    string? City,
    string? Region,
    string? PostalCode,
    string CountryCode,
    bool IsDefault);

/// <summary>CM-13 detail surface — identity + commercial + tax snapshot for workspace UI.</summary>
public sealed record CustomerDetailDto(
    Guid CustomerId,
    string CustomerNumber,
    string LegalName,
    string? TradingName,
    string? LegalNameAr,
    string? PreferredLanguage,
    string Status,
    Guid BusinessUnitId,
    Guid? SourceCrmAccountId,
    Guid? ParentCustomerId,
    Guid? MergedIntoCustomerId,
    decimal? CreditLimit,
    string? PaymentTerms,
    string? TaxRegistrationNumber,
    string? DefaultCurrencyCode,
    bool CreditHold,
    string? CreditHoldReason,
    DateTimeOffset? CreditHoldPlacedAt,
    bool OrderBlock,
    bool DeliveryBlock,
    bool BillingBlock,
    string? CommercialBlockReason,
    string RiskCategory,
    string? RiskReason,
    string? CreditClassCode,
    string? SalesChannelCode,
    decimal? OverLimitTolerancePercent,
    Guid? DefaultPaymentTermId,
    Guid? DefaultPriceBookId,
    string? FreightTerms,
    string? Incoterm,
    string? IncotermPlace,
    bool AllowPartialShipment,
    string? InvoiceDeliveryMethod,
    string VatTreatment,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<CustomerContactDto> Contacts,
    IReadOnlyList<CustomerAddressDto> Addresses);

public sealed record CustomerSummaryDto(
    Guid CustomerId,
    string CustomerNumber,
    string LegalName,
    string? TradingName,
    string Status,
    Guid BusinessUnitId,
    Guid? SourceCrmAccountId,
    bool CreditHold);

[Permission("Customer:Read")]
public sealed record GetCustomerDetailQuery(
    Guid TenantId,
    Guid CustomerId) : IRequest<CustomerDetailDto?>;

internal sealed class GetCustomerDetailHandler(
    ICustomerRepository customerRepository) : IRequestHandler<GetCustomerDetailQuery, CustomerDetailDto?>
{
    public async Task<CustomerDetailDto?> Handle(GetCustomerDetailQuery query, CancellationToken ct)
    {
        var customer = await customerRepository.FindByIdAsync(
            new CustomerId(query.CustomerId), new TenantId(query.TenantId), ct);
        if (customer is null) return null;

        return new CustomerDetailDto(
            customer.Id.Value,
            customer.CustomerNumber,
            customer.LegalName,
            customer.TradingName,
            customer.LegalNameAr,
            customer.PreferredLanguage,
            customer.Status.ToString(),
            customer.BusinessUnitId,
            customer.SourceCrmAccountId,
            customer.ParentCustomerId,
            customer.MergedIntoCustomerId,
            customer.CreditLimit,
            customer.PaymentTerms,
            customer.TaxRegistrationNumber,
            customer.DefaultCurrencyCode,
            customer.CreditHold,
            customer.CreditHoldReason,
            customer.CreditHoldPlacedAt,
            customer.OrderBlock,
            customer.DeliveryBlock,
            customer.BillingBlock,
            customer.CommercialBlockReason,
            customer.RiskCategory.ToString(),
            customer.RiskReason,
            customer.CreditClassCode,
            customer.SalesChannelCode,
            customer.OverLimitTolerancePercent,
            customer.DefaultPaymentTermId,
            customer.DefaultPriceBookId,
            customer.FreightTerms?.ToString(),
            customer.Incoterm?.ToString(),
            customer.IncotermPlace,
            customer.AllowPartialShipment,
            customer.InvoiceDeliveryMethod?.ToString(),
            customer.VatTreatment.ToString(),
            customer.CreatedAt,
            customer.UpdatedAt,
            customer.Contacts.Select(c => new CustomerContactDto(
                c.Id.Value, c.FullName, c.Email, c.Phone, c.IsPrimary, c.Usage.ToString())).ToList(),
            customer.Addresses.Select(a => new CustomerAddressDto(
                a.Id.Value, a.AddressType.ToString(), a.Line1, a.Line2, a.City, a.Region,
                a.PostalCode, a.CountryCode, a.IsDefault)).ToList());
    }
}

[Permission("Customer:Read")]

public sealed record ListCustomersByBusinessUnitQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IRequest<IReadOnlyList<CustomerSummaryDto>>;

internal sealed class ListCustomersByBusinessUnitHandler(
    ICustomerRepository customerRepository) : IRequestHandler<ListCustomersByBusinessUnitQuery, IReadOnlyList<CustomerSummaryDto>>
{
    public async Task<IReadOnlyList<CustomerSummaryDto>> Handle(
        ListCustomersByBusinessUnitQuery query, CancellationToken ct)
    {
        var list = await customerRepository.FindByBusinessUnitAsync(
            query.BusinessUnitId, new TenantId(query.TenantId), ct);

        return list.Select(c => new CustomerSummaryDto(
            c.Id.Value,
            c.CustomerNumber,
            c.LegalName,
            c.TradingName,
            c.Status.ToString(),
            c.BusinessUnitId,
            c.SourceCrmAccountId,
            c.CreditHold)).ToList();
    }
}
