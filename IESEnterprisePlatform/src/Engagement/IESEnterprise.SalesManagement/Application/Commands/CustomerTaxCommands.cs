using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Entities;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

[Permission("Customer:ManageTax")]
public sealed record AddCustomerTaxRegistrationCommand(
    Guid TenantId,
    Guid CustomerId,
    TaxJurisdiction Jurisdiction,
    TaxRegistrationKind Kind,
    string Number,
    DateOnly? ValidFrom,
    DateOnly? ValidTo,
    bool IsVerified) : IRequest<Guid>;

public sealed class AddCustomerTaxRegistrationHandler(
    ICustomerRepository customers,
    ICustomerTaxRegistrationRepository registrations) : IRequestHandler<AddCustomerTaxRegistrationCommand, Guid>
{
    public async Task<Guid> Handle(AddCustomerTaxRegistrationCommand request, CancellationToken ct)
    {
        var tenantId = new TenantId(request.TenantId);
        var customerId = new CustomerId(request.CustomerId);
        _ = await customers.FindByIdAsync(customerId, tenantId, ct)
            ?? throw new SalesDomainException($"Customer '{request.CustomerId}' not found.");

        var row = CustomerTaxRegistration.Create(
            tenantId, customerId, request.Jurisdiction, request.Kind, request.Number,
            request.ValidFrom, request.ValidTo, request.IsVerified);

        await registrations.AddAsync(row, ct);
        return row.Id;
    }
}

[Permission("Customer:ManageTax")]
public sealed record AddCustomerTaxExemptionCommand(
    Guid TenantId,
    Guid CustomerId,
    string CertificateNumber,
    string Reason,
    DateOnly ValidFrom,
    DateOnly ValidTo,
    string? IssuingBody) : IRequest<Guid>;

public sealed class AddCustomerTaxExemptionHandler(
    ICustomerRepository customers,
    ICustomerTaxExemptionRepository exemptions) : IRequestHandler<AddCustomerTaxExemptionCommand, Guid>
{
    public async Task<Guid> Handle(AddCustomerTaxExemptionCommand request, CancellationToken ct)
    {
        var tenantId = new TenantId(request.TenantId);
        var customerId = new CustomerId(request.CustomerId);
        _ = await customers.FindByIdAsync(customerId, tenantId, ct)
            ?? throw new SalesDomainException($"Customer '{request.CustomerId}' not found.");

        var row = CustomerTaxExemption.Create(
            tenantId, customerId, request.CertificateNumber, request.Reason,
            request.ValidFrom, request.ValidTo, request.IssuingBody);

        await exemptions.AddAsync(row, ct);
        return row.Id;
    }
}

[Permission("Customer:ManageTax")]
public sealed record SetCustomerVatTreatmentCommand(
    Guid TenantId,
    Guid CustomerId,
    VatTreatment VatTreatment) : IRequest;

public sealed class SetCustomerVatTreatmentHandler(ICustomerRepository customers)
    : IRequestHandler<SetCustomerVatTreatmentCommand>
{
    public async Task Handle(SetCustomerVatTreatmentCommand request, CancellationToken ct)
    {
        var customer = await customers.FindByIdAsync(
            new CustomerId(request.CustomerId), new TenantId(request.TenantId), ct)
            ?? throw new SalesDomainException($"Customer '{request.CustomerId}' not found.");
        customer.SetVatTreatment(request.VatTreatment);
        await customers.UpdateAsync(customer, ct);
    }
}

[Permission("Customer:Read")]
public sealed record GetCustomerTaxProfileForDateQuery(
    Guid TenantId,
    Guid CustomerId,
    DateOnly DocumentDate,
    TaxJurisdiction? PreferredJurisdiction) : IRequest<CustomerTaxProfileForDateDto>;

public sealed record CustomerTaxProfileForDateDto(
    Guid CustomerId,
    VatTreatment VatTreatment,
    string? ActiveRegistrationNumber,
    TaxJurisdiction? ActiveJurisdiction,
    TaxRegistrationKind? ActiveKind,
    bool HasActiveExemption,
    string? ExemptionCertificateNumber,
    string? LegacyTaxRegistrationNumber);

public sealed class GetCustomerTaxProfileForDateHandler(
    ICustomerRepository customers,
    ICustomerTaxRegistrationRepository registrations,
    ICustomerTaxExemptionRepository exemptions)
    : IRequestHandler<GetCustomerTaxProfileForDateQuery, CustomerTaxProfileForDateDto>
{
    public async Task<CustomerTaxProfileForDateDto> Handle(
        GetCustomerTaxProfileForDateQuery request, CancellationToken ct)
    {
        var tenantId = new TenantId(request.TenantId);
        var customerId = new CustomerId(request.CustomerId);
        var customer = await customers.FindByIdAsync(customerId, tenantId, ct)
            ?? throw new SalesDomainException($"Customer '{request.CustomerId}' not found.");

        var regs = await registrations.ListByCustomerAsync(tenantId, customerId, ct);
        var validRegs = regs.Where(r => r.IsValidOn(request.DocumentDate)).ToList();
        var preferred = request.PreferredJurisdiction is { } j
            ? validRegs.FirstOrDefault(r => r.Jurisdiction == j)
            : null;
        var activeReg = preferred ?? validRegs.OrderByDescending(r => r.IsVerified).FirstOrDefault();

        var exes = await exemptions.ListByCustomerAsync(tenantId, customerId, ct);
        var activeEx = exes.FirstOrDefault(e => e.IsActiveOn(request.DocumentDate));

        return new CustomerTaxProfileForDateDto(
            customerId.Value,
            customer.VatTreatment,
            activeReg?.Number,
            activeReg?.Jurisdiction,
            activeReg?.Kind,
            activeEx is not null,
            activeEx?.CertificateNumber,
            customer.TaxRegistrationNumber);
    }
}

public interface ICustomerTaxRegistrationRepository
{
    Task AddAsync(CustomerTaxRegistration row, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerTaxRegistration>> ListByCustomerAsync(
        TenantId tenantId, CustomerId customerId, CancellationToken ct = default);
}

public interface ICustomerTaxExemptionRepository
{
    Task AddAsync(CustomerTaxExemption row, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerTaxExemption>> ListByCustomerAsync(
        TenantId tenantId, CustomerId customerId, CancellationToken ct = default);
}
