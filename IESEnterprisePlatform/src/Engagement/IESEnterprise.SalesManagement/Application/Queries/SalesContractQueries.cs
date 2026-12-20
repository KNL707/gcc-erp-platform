using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Queries;

public sealed record SalesContractLineDto(
    Guid LineId, string Description, Guid? ProductId,
    decimal Quantity, decimal UnitPrice, decimal LineTotal, string CurrencyCode);

public sealed record SalesContractSummaryDto(
    Guid ContractId, string ContractNumber, Guid CustomerId, string Status,
    string CurrencyCode, decimal TotalValue, DateOnly? EffectiveDate, DateOnly? ExpiryDate,
    Guid? SourceQuoteId, DateTimeOffset CreatedAt);

public sealed record SalesContractDetailDto(
    Guid ContractId, string ContractNumber, Guid CustomerId, string Status,
    string CurrencyCode, decimal TotalValue, DateOnly? EffectiveDate, DateOnly? ExpiryDate,
    Guid? SourceQuoteId, string? Notes, DateTimeOffset CreatedAt, DateTimeOffset? ActivatedAt,
    IReadOnlyList<SalesContractLineDto> Lines);

[Permission("Contract:Read")]
public sealed record ListSalesContractsQuery(
    Guid TenantId, Guid BusinessUnitId, Guid? CustomerId = null, string? Status = null)
    : IRequest<IReadOnlyList<SalesContractSummaryDto>>, IBusinessUnitScoped
{
    Guid IBusinessUnitScoped.BusinessUnitId => BusinessUnitId;
}

internal sealed class ListSalesContractsHandler(SalesDbContext db)
    : IRequestHandler<ListSalesContractsQuery, IReadOnlyList<SalesContractSummaryDto>>
{
    public async Task<IReadOnlyList<SalesContractSummaryDto>> Handle(
        ListSalesContractsQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var q = db.SalesContracts.AsNoTracking().Where(c =>
            EF.Property<TenantId>(c, "TenantId") == tenantId
            && c.BusinessUnitId == query.BusinessUnitId);

        if (query.CustomerId is { } cust)
            q = q.Where(c => c.CustomerId == cust);
        if (!string.IsNullOrWhiteSpace(query.Status)
            && Enum.TryParse<SalesContractStatus>(query.Status, true, out var st))
            q = q.Where(c => c.Status == st);

        return await q.OrderByDescending(c => c.CreatedAt)
            .Select(c => new SalesContractSummaryDto(
                c.Id.Value, c.ContractNumber, c.CustomerId, c.Status.ToString(),
                c.CurrencyCode, c.TotalValue, c.EffectiveDate, c.ExpiryDate,
                c.SourceQuoteId, c.CreatedAt))
            .ToListAsync(ct);
    }
}

[Permission("Contract:Read")]
public sealed record GetSalesContractQuery(Guid TenantId, Guid ContractId)
    : IRequest<SalesContractDetailDto?>;

internal sealed class GetSalesContractHandler(SalesDbContext db)
    : IRequestHandler<GetSalesContractQuery, SalesContractDetailDto?>
{
    public async Task<SalesContractDetailDto?> Handle(GetSalesContractQuery query, CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);
        var id = new SalesContractId(query.ContractId);
        var c = await db.SalesContracts.AsNoTracking()
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(
                x => x.Id == id && EF.Property<TenantId>(x, "TenantId") == tenantId, ct);
        if (c is null) return null;

        return new SalesContractDetailDto(
            c.Id.Value, c.ContractNumber, c.CustomerId, c.Status.ToString(),
            c.CurrencyCode, c.TotalValue, c.EffectiveDate, c.ExpiryDate,
            c.SourceQuoteId, c.Notes, c.CreatedAt, c.ActivatedAt,
            c.Lines.OrderBy(l => l.SortOrder).Select(l => new SalesContractLineDto(
                l.Id, l.Description, l.ProductId, l.Quantity, l.UnitPrice, l.LineTotal, l.CurrencyCode)).ToList());
    }
}
