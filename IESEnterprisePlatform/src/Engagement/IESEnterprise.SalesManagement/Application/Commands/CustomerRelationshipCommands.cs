using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Entities;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

[Permission("Customer:ManageRelationships")]
public sealed record AddCustomerRelationshipCommand(
    Guid TenantId,
    Guid FromCustomerId,
    Guid ToCustomerId,
    CustomerRelationshipKind Kind,
    Guid CreatedByUserId,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    string? Notes) : IRequest<Guid>;

public sealed class AddCustomerRelationshipHandler(
    ICustomerRepository customers,
    ICustomerRelationshipRepository relationships) : IRequestHandler<AddCustomerRelationshipCommand, Guid>
{
    public async Task<Guid> Handle(AddCustomerRelationshipCommand request, CancellationToken ct)
    {
        var tenantId = new TenantId(request.TenantId);
        var fromId = new CustomerId(request.FromCustomerId);
        var toId = new CustomerId(request.ToCustomerId);

        _ = await customers.FindByIdAsync(fromId, tenantId, ct)
            ?? throw new SalesDomainException($"From customer '{request.FromCustomerId}' not found.");
        _ = await customers.FindByIdAsync(toId, tenantId, ct)
            ?? throw new SalesDomainException($"To customer '{request.ToCustomerId}' not found.");

        var existing = await relationships.FindActiveAsync(
            tenantId, fromId, toId, request.Kind, DateOnly.FromDateTime(DateTime.UtcNow), ct);
        if (existing is not null)
            throw new SalesDomainException(
                $"An active {request.Kind} relationship already exists between these customers.");

        if (request.Kind == CustomerRelationshipKind.PaysFor)
        {
            var otherPayer = await relationships.FindActivePayerForAsync(
                tenantId, toId, DateOnly.FromDateTime(DateTime.UtcNow), ct);
            if (otherPayer is not null)
                throw new SalesDomainException(
                    $"Customer '{request.ToCustomerId}' already has an active payer relationship.");
        }

        var row = Domain.Entities.CustomerRelationship.Create(
            tenantId, fromId, toId, request.Kind, request.CreatedByUserId,
            request.EffectiveFrom, request.EffectiveTo, request.Notes);

        await relationships.AddAsync(row, ct);
        return row.Id;
    }
}

[Permission("Customer:ManageRelationships")]
public sealed record EndCustomerRelationshipCommand(
    Guid TenantId,
    Guid RelationshipId,
    DateOnly EffectiveTo) : IRequest;

public sealed class EndCustomerRelationshipHandler(
    ICustomerRelationshipRepository relationships) : IRequestHandler<EndCustomerRelationshipCommand>
{
    public async Task Handle(EndCustomerRelationshipCommand request, CancellationToken ct)
    {
        var row = await relationships.FindByIdAsync(
            request.RelationshipId, new TenantId(request.TenantId), ct)
            ?? throw new SalesDomainException($"Relationship '{request.RelationshipId}' not found.");
        row.End(request.EffectiveTo);
        await relationships.UpdateAsync(row, ct);
    }
}

[Permission("Customer:Read")]
public sealed record ListCustomerRelationshipsQuery(
    Guid TenantId,
    Guid CustomerId,
    bool AsFromOnly = false) : IRequest<IReadOnlyList<CustomerRelationshipDto>>;

public sealed record CustomerRelationshipDto(
    Guid Id,
    Guid FromCustomerId,
    Guid ToCustomerId,
    CustomerRelationshipKind Kind,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string? Notes,
    bool IsActiveToday);

public sealed class ListCustomerRelationshipsHandler(
    ICustomerRelationshipRepository relationships)
    : IRequestHandler<ListCustomerRelationshipsQuery, IReadOnlyList<CustomerRelationshipDto>>
{
    public async Task<IReadOnlyList<CustomerRelationshipDto>> Handle(
        ListCustomerRelationshipsQuery request, CancellationToken ct)
    {
        var tenantId = new TenantId(request.TenantId);
        var customerId = new CustomerId(request.CustomerId);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var rows = request.AsFromOnly
            ? await relationships.ListByFromAsync(tenantId, customerId, ct)
            : await relationships.ListInvolvingAsync(tenantId, customerId, ct);

        return rows.Select(r => new CustomerRelationshipDto(
            r.Id,
            r.FromCustomerId.Value,
            r.ToCustomerId.Value,
            r.Kind,
            r.EffectiveFrom,
            r.EffectiveTo,
            r.Notes,
            r.IsActiveOn(today))).ToList();
    }
}

public interface ICustomerRelationshipRepository
{
    Task AddAsync(Domain.Entities.CustomerRelationship row, CancellationToken ct = default);
    Task UpdateAsync(Domain.Entities.CustomerRelationship row, CancellationToken ct = default);
    Task<Domain.Entities.CustomerRelationship?> FindByIdAsync(Guid id, TenantId tenantId, CancellationToken ct = default);
    Task<Domain.Entities.CustomerRelationship?> FindActiveAsync(
        TenantId tenantId, CustomerId from, CustomerId to, CustomerRelationshipKind kind, DateOnly asOf, CancellationToken ct = default);
    Task<Domain.Entities.CustomerRelationship?> FindActivePayerForAsync(
        TenantId tenantId, CustomerId payee, DateOnly asOf, CancellationToken ct = default);
    Task<IReadOnlyList<Domain.Entities.CustomerRelationship>> ListByFromAsync(
        TenantId tenantId, CustomerId from, CancellationToken ct = default);
    Task<IReadOnlyList<Domain.Entities.CustomerRelationship>> ListInvolvingAsync(
        TenantId tenantId, CustomerId customerId, CancellationToken ct = default);
    Task<IReadOnlyList<Domain.Entities.CustomerRelationship>> ListActivePaysForFromAsync(
        TenantId tenantId, CustomerId from, DateOnly asOf, CancellationToken ct = default);
}
