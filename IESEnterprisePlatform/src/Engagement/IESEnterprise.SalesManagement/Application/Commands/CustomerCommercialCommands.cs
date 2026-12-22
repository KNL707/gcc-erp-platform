using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Entities;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

[Permission("Customer:ManageCredit")]
public sealed record PlaceCustomerCreditHoldCommand(
    Guid TenantId, Guid CustomerId, string Reason, Guid PlacedByUserId) : IRequest;

public sealed class PlaceCustomerCreditHoldHandler(ICustomerRepository customers)
    : IRequestHandler<PlaceCustomerCreditHoldCommand>
{
    public async Task Handle(PlaceCustomerCreditHoldCommand request, CancellationToken ct)
    {
        var customer = await customers.FindByIdAsync(
            new CustomerId(request.CustomerId), new TenantId(request.TenantId), ct)
            ?? throw new SalesDomainException($"Customer '{request.CustomerId}' not found.");
        customer.PlaceCreditHold(request.Reason, request.PlacedByUserId);
        await customers.UpdateAsync(customer, ct);
    }
}

[Permission("Customer:ManageCredit")]
public sealed record ReleaseCustomerCreditHoldCommand(
    Guid TenantId, Guid CustomerId, Guid ReleasedByUserId) : IRequest;

public sealed class ReleaseCustomerCreditHoldHandler(ICustomerRepository customers)
    : IRequestHandler<ReleaseCustomerCreditHoldCommand>
{
    public async Task Handle(ReleaseCustomerCreditHoldCommand request, CancellationToken ct)
    {
        var customer = await customers.FindByIdAsync(
            new CustomerId(request.CustomerId), new TenantId(request.TenantId), ct)
            ?? throw new SalesDomainException($"Customer '{request.CustomerId}' not found.");
        customer.ReleaseCreditHold(request.ReleasedByUserId);
        await customers.UpdateAsync(customer, ct);
    }
}

[Permission("Customer:ManageCredit")]
public sealed record SetCustomerCreditLimitCommand(
    Guid TenantId,
    Guid CustomerId,
    decimal? Amount,
    decimal? OverLimitTolerancePercent,
    Guid ChangedByUserId,
    Guid? ApprovedByUserId,
    string? ChangeReason) : IRequest;

public sealed class SetCustomerCreditLimitHandler(
    ICustomerRepository customers,
    ICustomerCreditLimitHistoryRepository history) : IRequestHandler<SetCustomerCreditLimitCommand>
{
    public async Task Handle(SetCustomerCreditLimitCommand request, CancellationToken ct)
    {
        var tenantId = new TenantId(request.TenantId);
        var customerId = new CustomerId(request.CustomerId);
        var customer = await customers.FindByIdAsync(customerId, tenantId, ct)
            ?? throw new SalesDomainException($"Customer '{request.CustomerId}' not found.");

        var previous = customer.CreditLimit;
        await history.CloseOpenAsync(tenantId, customerId, DateTimeOffset.UtcNow, ct);

        customer.SetCreditLimit(request.Amount, request.OverLimitTolerancePercent);
        var row = CustomerCreditLimitHistory.Record(
            tenantId, customerId, previous, request.Amount,
            request.OverLimitTolerancePercent ?? customer.OverLimitTolerancePercent,
            request.ChangedByUserId, request.ApprovedByUserId, request.ChangeReason);

        await history.AddAsync(row, ct);
        await customers.UpdateAsync(customer, ct);
    }
}

[Permission("Customer:ManageTerms")]
public sealed record SetCustomerCommercialDefaultsCommand(
    Guid TenantId,
    Guid CustomerId,
    Guid? DefaultPaymentTermId,
    Guid? DefaultPriceBookId,
    FreightTerms? FreightTerms,
    Incoterm2020? Incoterm,
    string? IncotermPlace,
    bool? AllowPartialShipment,
    InvoiceDeliveryMethod? InvoiceDeliveryMethod,
    string? SalesChannelCode) : IRequest;

public sealed class SetCustomerCommercialDefaultsHandler(ICustomerRepository customers)
    : IRequestHandler<SetCustomerCommercialDefaultsCommand>
{
    public async Task Handle(SetCustomerCommercialDefaultsCommand request, CancellationToken ct)
    {
        var customer = await customers.FindByIdAsync(
            new CustomerId(request.CustomerId), new TenantId(request.TenantId), ct)
            ?? throw new SalesDomainException($"Customer '{request.CustomerId}' not found.");

        customer.SetCommercialDefaults(
            request.DefaultPaymentTermId, request.DefaultPriceBookId,
            request.FreightTerms, request.Incoterm, request.IncotermPlace,
            request.AllowPartialShipment, request.InvoiceDeliveryMethod, request.SalesChannelCode);

        await customers.UpdateAsync(customer, ct);
    }
}

[Permission("Customer:ManageCredit")]
public sealed record SetCustomerRiskCommand(
    Guid TenantId, Guid CustomerId, RiskCategory RiskCategory, string? Reason) : IRequest;

public sealed class SetCustomerRiskHandler(ICustomerRepository customers)
    : IRequestHandler<SetCustomerRiskCommand>
{
    public async Task Handle(SetCustomerRiskCommand request, CancellationToken ct)
    {
        var customer = await customers.FindByIdAsync(
            new CustomerId(request.CustomerId), new TenantId(request.TenantId), ct)
            ?? throw new SalesDomainException($"Customer '{request.CustomerId}' not found.");
        customer.SetRisk(request.RiskCategory, request.Reason);
        await customers.UpdateAsync(customer, ct);
    }
}

public interface ICustomerCreditLimitHistoryRepository
{
    Task AddAsync(CustomerCreditLimitHistory row, CancellationToken ct = default);
    Task CloseOpenAsync(TenantId tenantId, CustomerId customerId, DateTimeOffset effectiveTo, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerCreditLimitHistory>> ListByCustomerAsync(
        TenantId tenantId, CustomerId customerId, CancellationToken ct = default);
}
