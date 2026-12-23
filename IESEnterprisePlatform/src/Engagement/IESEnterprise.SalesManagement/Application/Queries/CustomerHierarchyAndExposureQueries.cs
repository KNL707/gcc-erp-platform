using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Queries;

public sealed record CustomerHierarchyNodeDto(
    Guid CustomerId,
    string CustomerNumber,
    string LegalName,
    string? LegalNameAr,
    string Status,
    Guid? ParentCustomerId,
    decimal? CreditLimit,
    bool CreditHold,
    int Depth);

[Permission("Customer:Read")]
public sealed record GetCustomerHierarchyQuery(
    Guid TenantId,
    Guid CustomerId) : IRequest<IReadOnlyList<CustomerHierarchyNodeDto>>;

internal sealed class GetCustomerHierarchyHandler(
    ICustomerRepository customers) : IRequestHandler<GetCustomerHierarchyQuery, IReadOnlyList<CustomerHierarchyNodeDto>>
{
    public async Task<IReadOnlyList<CustomerHierarchyNodeDto>> Handle(
        GetCustomerHierarchyQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var root = await customers.FindByIdAsync(new CustomerId(query.CustomerId), tenantId, ct);
        if (root is null) return Array.Empty<CustomerHierarchyNodeDto>();

        var result = new List<CustomerHierarchyNodeDto>();
        await WalkAsync(root, 0, result, customers, tenantId, ct, new HashSet<Guid>());
        return result;
    }

    private static async Task WalkAsync(
        Customer node, int depth,
        List<CustomerHierarchyNodeDto> sink,
        ICustomerRepository customers, TenantId tenantId, CancellationToken ct,
        HashSet<Guid> visited)
    {
        if (!visited.Add(node.Id.Value) || depth > 8) return;

        sink.Add(new CustomerHierarchyNodeDto(
            node.Id.Value, node.CustomerNumber, node.LegalName, node.LegalNameAr,
            node.Status.ToString(), node.ParentCustomerId, node.CreditLimit, node.CreditHold, depth));

        var children = await customers.FindByParentCustomerIdAsync(node.Id.Value, tenantId, ct);
        foreach (var child in children.OrderBy(c => c.LegalName))
            await WalkAsync(child, depth + 1, sink, customers, tenantId, ct, visited);
    }
}

public sealed record CustomerExposureDto(
    Guid CustomerId,
    decimal? CreditLimit,
    decimal OpenOrderExposure,
    decimal UtilizationPercent,
    int OpenOrderCount,
    bool OverLimit);

[Permission("Customer:Read")]
public sealed record GetCustomerExposureQuery(
    Guid TenantId,
    Guid CustomerId) : IRequest<CustomerExposureDto?>;

internal sealed class GetCustomerExposureHandler(
    ICustomerRepository customers,
    SalesDbContext db) : IRequestHandler<GetCustomerExposureQuery, CustomerExposureDto?>
{
    public async Task<CustomerExposureDto?> Handle(GetCustomerExposureQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var customer = await customers.FindByIdAsync(new CustomerId(query.CustomerId), tenantId, ct);
        if (customer is null) return null;

        var orders = await db.SalesOrders.AsNoTracking()
            .Where(o => o.CustomerId == query.CustomerId
                     && EF.Property<TenantId>(o, "TenantId") == tenantId
                     && (o.Status == SalesOrderStatus.Confirmed
                         || o.Status == SalesOrderStatus.Fulfilled))
            .Include(o => o.Lines)
            .ToListAsync(ct);

        var exposure = orders.Sum(o => o.GrandTotal);
        var limit = customer.CreditLimit;
        var pct = limit is > 0 ? Math.Round(exposure / limit.Value * 100m, 1) : 0m;
        var over = limit is > 0 && exposure > limit.Value;

        return new CustomerExposureDto(
            query.CustomerId, limit, exposure, pct, orders.Count, over);
    }
}
