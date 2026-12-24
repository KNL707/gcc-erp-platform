using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

// ── CreateCustomerCommand ─────────────────────────────────────────────────────

[Permission("Customer:Create")]
public sealed record CreateCustomerCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    string LegalName,
    string? TradingName = null,
    string? CustomerNumber = null,
    Guid? SourceCrmAccountId = null,
    string? PrimaryContactName = null,
    string? PrimaryContactEmail = null,
    string? PrimaryContactPhone = null) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class CreateCustomerHandler(
    ICustomerRepository customerRepository,
    CustomerNumberAllocator numberAllocator) : IRequestHandler<CreateCustomerCommand, Guid>
{
    public async Task<Guid> Handle(CreateCustomerCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);

        if (command.SourceCrmAccountId is { } accountId && accountId != Guid.Empty)
        {
            var existing = await customerRepository.FindBySourceCrmAccountIdAsync(accountId, tenantId, ct);
            if (existing is not null)
                return existing.Id.Value;
        }

        var number = await numberAllocator.AllocateAsync(
            command.TenantId,
            command.BusinessUnitId,
            command.CustomerNumber,
            command.SourceCrmAccountId?.ToString("N")[..8] ?? Guid.NewGuid().ToString("N")[..8],
            ct);

        var customer = command.SourceCrmAccountId is { } src && src != Guid.Empty
            ? Customer.CreateFromCrmAccount(
                tenantId, command.BusinessUnitId, number, src, command.LegalName, command.TradingName)
            : Customer.Create(
                tenantId, command.BusinessUnitId, number, command.LegalName, command.TradingName);

        if (!string.IsNullOrWhiteSpace(command.PrimaryContactName))
        {
            customer.AddContact(
                command.PrimaryContactName,
                command.PrimaryContactEmail,
                command.PrimaryContactPhone,
                setAsPrimary: true);
        }

        await customerRepository.AddAsync(customer, ct);
        return customer.Id.Value;
    }
}

// ── UpdateCustomerCommand ─────────────────────────────────────────────────────

[Permission("Customer:Manage")]
public sealed record UpdateCustomerCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CustomerId,
    string LegalName,
    string? TradingName = null,
    decimal? CreditLimit = null,
    string? PaymentTerms = null,
    string? TaxRegistrationNumber = null,
    string? DefaultCurrencyCode = null,
    string? LegalNameAr = null,
    string? PreferredLanguage = null) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class UpdateCustomerHandler(
    ICustomerRepository customerRepository) : IRequestHandler<UpdateCustomerCommand, Unit>
{
    public async Task<Unit> Handle(UpdateCustomerCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var id = new CustomerId(command.CustomerId);

        var customer = await customerRepository.FindByIdAsync(id, tenantId, ct)
            ?? throw new SalesDomainException($"Customer '{command.CustomerId}' not found.");

        customer.UpdateProfile(
            command.LegalName,
            command.TradingName,
            command.CreditLimit,
            command.PaymentTerms,
            command.TaxRegistrationNumber,
            command.DefaultCurrencyCode,
            command.LegalNameAr,
            command.PreferredLanguage);

        await customerRepository.UpdateAsync(customer, ct);
        return Unit.Value;
    }
}

// ── AddCustomerContactCommand ─────────────────────────────────────────────────

[Permission("Customer:Manage")]
public sealed record AddCustomerContactCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CustomerId,
    string FullName,
    string? Email = null,
    string? Phone = null,
    bool SetAsPrimary = false) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AddCustomerContactHandler(
    ICustomerRepository customerRepository) : IRequestHandler<AddCustomerContactCommand, Guid>
{
    public async Task<Guid> Handle(AddCustomerContactCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var id = new CustomerId(command.CustomerId);

        var customer = await customerRepository.FindByIdAsync(id, tenantId, ct)
            ?? throw new SalesDomainException($"Customer '{command.CustomerId}' not found.");

        var contactId = customer.AddContact(
            command.FullName, command.Email, command.Phone, command.SetAsPrimary);

        await customerRepository.UpdateAsync(customer, ct);
        return contactId.Value;
    }
}

// ── SetPrimaryContactCommand ──────────────────────────────────────────────────

[Permission("Customer:Manage")]
public sealed record SetPrimaryContactCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CustomerId,
    Guid ContactId) : ICommand, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class SetPrimaryContactHandler(
    ICustomerRepository customerRepository) : IRequestHandler<SetPrimaryContactCommand, Unit>
{
    public async Task<Unit> Handle(SetPrimaryContactCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var id = new CustomerId(command.CustomerId);

        var customer = await customerRepository.FindByIdAsync(id, tenantId, ct)
            ?? throw new SalesDomainException($"Customer '{command.CustomerId}' not found.");

        customer.SetPrimaryContact(new CustomerContactId(command.ContactId));
        await customerRepository.UpdateAsync(customer, ct);
        return Unit.Value;
    }
}

// ── AddCustomerAddressCommand ─────────────────────────────────────────────────

[Permission("Customer:Manage")]
public sealed record AddCustomerAddressCommand(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CustomerId,
    string AddressType,
    string Line1,
    string CountryCode,
    string? Line2 = null,
    string? City = null,
    string? Region = null,
    string? PostalCode = null,
    bool SetAsDefault = false) : ICommand<Guid>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class AddCustomerAddressHandler(
    ICustomerRepository customerRepository) : IRequestHandler<AddCustomerAddressCommand, Guid>
{
    public async Task<Guid> Handle(AddCustomerAddressCommand command, CancellationToken ct)
    {
        var tenantId = new TenantId(command.TenantId);
        var id = new CustomerId(command.CustomerId);

        var customer = await customerRepository.FindByIdAsync(id, tenantId, ct)
            ?? throw new SalesDomainException($"Customer '{command.CustomerId}' not found.");

        if (!Enum.TryParse<CustomerAddressType>(command.AddressType, ignoreCase: true, out var addressType))
            throw new SalesDomainException($"Unknown AddressType '{command.AddressType}'.");

        var addressId = customer.AddAddress(
            addressType,
            command.Line1,
            command.Line2,
            command.City,
            command.Region,
            command.PostalCode,
            command.CountryCode,
            command.SetAsDefault);

        await customerRepository.UpdateAsync(customer, ct);
        return addressId.Value;
    }
}
