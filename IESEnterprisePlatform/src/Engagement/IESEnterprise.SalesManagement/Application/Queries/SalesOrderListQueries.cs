using IESEnterprise.Platform.SharedKernel.Domain.Primitives;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Application.Queries;

/// <summary>
/// SLS-11 — list SalesOrders for a BU. Two-step raw SQL into a flat DTO
/// (Rules 5.33–5.37; no LINQ over owned lines).
/// </summary>
[Permission("SalesOrder:Read")]
public sealed record ListSalesOrdersByBusinessUnitQuery(
    Guid TenantId,
    Guid BusinessUnitId) : IRequest<IReadOnlyList<SalesOrderListItemDto>>;

public sealed record SalesOrderListItemDto(
    Guid Id,
    string OrderNumber,
    string Status,
    Guid BusinessUnitId,
    Guid? SourceQuoteId,
    Guid? AccountId,
    Guid? SalesRepUserId,
    decimal Subtotal,
    decimal TotalTax,
    decimal GrandTotal,
    string? BaseCurrencyCode,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ConfirmedAt);

/// <summary>EF projection shape for SqlQueryRaw (public setters required).</summary>
public sealed class SalesOrderListRow
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; } = "";
    public string Status { get; set; } = "";
    public Guid BusinessUnitId { get; set; }
    public Guid? SourceQuoteId { get; set; }
    public Guid? AccountId { get; set; }
    public Guid? SalesRepUserId { get; set; }
    public decimal Subtotal { get; set; }
    public decimal TotalTax { get; set; }
    public decimal GrandTotal { get; set; }
    public string? BaseCurrencyCode { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
}

internal sealed class ListSalesOrdersByBusinessUnitQueryHandler(
    SalesDbContext db)
    : IRequestHandler<ListSalesOrdersByBusinessUnitQuery, IReadOnlyList<SalesOrderListItemDto>>
{
    public async Task<IReadOnlyList<SalesOrderListItemDto>> Handle(
        ListSalesOrdersByBusinessUnitQuery query,
        CancellationToken ct)
    {
        // Two-step: SQL in a local, then SqlQueryRaw (rule 5.33).
        var sql = """
            SELECT
                o.Id,
                o.OrderNumber,
                o.Status,
                o.BusinessUnitId,
                o.SourceQuoteId,
                o.AccountId,
                o.SalesRepUserId,
                o.Subtotal,
                o.TotalTax,
                o.GrandTotal,
                o.BaseCurrencyCode,
                o.CreatedAt,
                o.ConfirmedAt
            FROM sales.SalesOrders AS o
            WHERE o.TenantId = @tenantId
              AND o.BusinessUnitId = @businessUnitId
            ORDER BY o.CreatedAt DESC
            """;

        var rows = await db.Database
            .SqlQueryRaw<SalesOrderListRow>(
                sql,
                new SqlParameter("@tenantId", query.TenantId),
                new SqlParameter("@businessUnitId", query.BusinessUnitId))
            .ToListAsync(ct);

        return rows
            .Select(r => new SalesOrderListItemDto(
                r.Id,
                r.OrderNumber,
                r.Status,
                r.BusinessUnitId,
                r.SourceQuoteId,
                r.AccountId,
                r.SalesRepUserId,
                r.Subtotal,
                r.TotalTax,
                r.GrandTotal,
                r.BaseCurrencyCode,
                r.CreatedAt,
                r.ConfirmedAt))
            .ToList();
    }
}
