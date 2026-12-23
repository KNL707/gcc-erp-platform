using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Exceptions;
using MediatR;

namespace IESEnterprise.SalesManagement.Application.Commands;

[Permission("SalesSettings:Manage")]
public sealed record SeedSalesLookupsCommand(Guid TenantId) : IRequest<int>;

public sealed class SeedSalesLookupsHandler(ISalesLookupRepository lookups)
    : IRequestHandler<SeedSalesLookupsCommand, int>
{
    public async Task<int> Handle(SeedSalesLookupsCommand request, CancellationToken ct)
    {
        var tenantId = new TenantId(request.TenantId);
        var existing = await lookups.ListByTenantAsync(tenantId, ct);
        if (existing.Count > 0)
            return 0;

        var seeds = SalesLookup.SeedDefaults(tenantId);
        foreach (var row in seeds)
            await lookups.AddAsync(row, ct);
        return seeds.Count;
    }
}

[Permission("SalesSettings:Manage")]
public sealed record CreateSalesLookupCommand(
    Guid TenantId, string Category, string Code, string DisplayName, int SortOrder) : IRequest<Guid>;

public sealed class CreateSalesLookupHandler(ISalesLookupRepository lookups)
    : IRequestHandler<CreateSalesLookupCommand, Guid>
{
    public async Task<Guid> Handle(CreateSalesLookupCommand request, CancellationToken ct)
    {
        var row = SalesLookup.Create(
            new TenantId(request.TenantId), request.Category, request.Code, request.DisplayName, request.SortOrder);
        await lookups.AddAsync(row, ct);
        return row.Id.Value;
    }
}

[Permission("SalesSettings:Manage")]
public sealed record UpdateSalesLookupCommand(
    Guid TenantId, Guid LookupId, string DisplayName, int SortOrder, bool IsActive) : IRequest;

public sealed class UpdateSalesLookupHandler(ISalesLookupRepository lookups)
    : IRequestHandler<UpdateSalesLookupCommand>
{
    public async Task Handle(UpdateSalesLookupCommand request, CancellationToken ct)
    {
        var row = await lookups.FindByIdAsync(request.LookupId, new TenantId(request.TenantId), ct)
            ?? throw new SalesDomainException($"Lookup '{request.LookupId}' not found.");
        row.Rename(request.DisplayName);
        row.SetSortOrder(request.SortOrder);
        if (request.IsActive) row.Activate();
        else row.Deactivate();
        await lookups.UpdateAsync(row, ct);
    }
}

[Permission("SalesSettings:Read")]
public sealed record ListSalesLookupsQuery(Guid TenantId, string? Category = null)
    : IRequest<IReadOnlyList<SalesLookupDto>>;

public sealed record SalesLookupDto(
    Guid Id, string Category, string Code, string DisplayName, int SortOrder, bool IsActive, bool IsSystemSeed);

public sealed class ListSalesLookupsHandler(ISalesLookupRepository lookups)
    : IRequestHandler<ListSalesLookupsQuery, IReadOnlyList<SalesLookupDto>>
{
    public async Task<IReadOnlyList<SalesLookupDto>> Handle(ListSalesLookupsQuery request, CancellationToken ct)
    {
        var rows = await lookups.ListByTenantAsync(new TenantId(request.TenantId), ct);
        if (!string.IsNullOrWhiteSpace(request.Category))
            rows = rows.Where(r => r.Category.Equals(request.Category, StringComparison.OrdinalIgnoreCase)).ToList();
        return rows.OrderBy(r => r.Category).ThenBy(r => r.SortOrder)
            .Select(r => new SalesLookupDto(r.Id.Value, r.Category, r.Code, r.DisplayName, r.SortOrder, r.IsActive, r.IsSystemSeed))
            .ToList();
    }
}

public interface ISalesLookupRepository
{
    Task AddAsync(SalesLookup row, CancellationToken ct = default);
    Task UpdateAsync(SalesLookup row, CancellationToken ct = default);
    Task<SalesLookup?> FindByIdAsync(Guid id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<SalesLookup>> ListByTenantAsync(TenantId tenantId, CancellationToken ct = default);
}

[Permission("SalesSettings:Manage")]
public sealed record CreatePaymentTermCommand(
    Guid TenantId, string Code, string Name, int NetDays,
    decimal? EarlyPayDiscountPercent, int? EarlyPayDiscountDays) : IRequest<Guid>;

public sealed class CreatePaymentTermHandler(IPaymentTermRepository terms)
    : IRequestHandler<CreatePaymentTermCommand, Guid>
{
    public async Task<Guid> Handle(CreatePaymentTermCommand request, CancellationToken ct)
    {
        var term = PaymentTerm.Create(
            new TenantId(request.TenantId), request.Code, request.Name, request.NetDays,
            request.EarlyPayDiscountPercent, request.EarlyPayDiscountDays);
        await terms.AddAsync(term, ct);
        return term.Id.Value;
    }
}

[Permission("SalesSettings:Manage")]
public sealed record UpdatePaymentTermCommand(
    Guid TenantId, Guid PaymentTermId, string Name, int NetDays,
    decimal? EarlyPayDiscountPercent, int? EarlyPayDiscountDays, bool IsActive) : IRequest;

public sealed class UpdatePaymentTermHandler(IPaymentTermRepository terms)
    : IRequestHandler<UpdatePaymentTermCommand>
{
    public async Task Handle(UpdatePaymentTermCommand request, CancellationToken ct)
    {
        var term = await terms.FindByIdAsync(request.PaymentTermId, new TenantId(request.TenantId), ct)
            ?? throw new SalesDomainException($"Payment term '{request.PaymentTermId}' not found.");
        term.Update(request.Name, request.NetDays, request.EarlyPayDiscountPercent, request.EarlyPayDiscountDays);
        if (request.IsActive) term.Activate();
        else term.Deactivate();
        await terms.UpdateAsync(term, ct);
    }
}

[Permission("SalesSettings:Read")]
public sealed record ListPaymentTermsQuery(Guid TenantId, bool ActiveOnly = false)
    : IRequest<IReadOnlyList<PaymentTermDto>>;

public sealed record PaymentTermDto(
    Guid Id, string Code, string Name, int NetDays,
    decimal? EarlyPayDiscountPercent, int? EarlyPayDiscountDays, bool IsActive);

public sealed class ListPaymentTermsHandler(IPaymentTermRepository terms)
    : IRequestHandler<ListPaymentTermsQuery, IReadOnlyList<PaymentTermDto>>
{
    public async Task<IReadOnlyList<PaymentTermDto>> Handle(ListPaymentTermsQuery request, CancellationToken ct)
    {
        var rows = await terms.ListByTenantAsync(new TenantId(request.TenantId), ct);
        if (request.ActiveOnly)
            rows = rows.Where(t => t.IsActive).ToList();
        return rows.OrderBy(t => t.Code)
            .Select(t => new PaymentTermDto(
                t.Id.Value, t.Code, t.Name, t.NetDays,
                t.EarlyPayDiscountPercent, t.EarlyPayDiscountDays, t.IsActive))
            .ToList();
    }
}

public interface IPaymentTermRepository
{
    Task AddAsync(PaymentTerm term, CancellationToken ct = default);
    Task UpdateAsync(PaymentTerm term, CancellationToken ct = default);
    Task<PaymentTerm?> FindByIdAsync(Guid id, TenantId tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<PaymentTerm>> ListByTenantAsync(TenantId tenantId, CancellationToken ct = default);
}
