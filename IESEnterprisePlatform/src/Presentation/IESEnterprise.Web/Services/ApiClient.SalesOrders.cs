using IESEnterprise.SalesManagement.Application.Queries;
using System.Net.Http.Json;

namespace IESEnterprise.Web.Services;

/// <summary>
/// SLS-11 — SalesOrder HTTP methods. Requires <c>public sealed partial class ApiClient</c>.
/// </summary>
public sealed partial class ApiClient
{
    public Task<IReadOnlyList<SalesOrderListItemDto>?> ListSalesOrdersAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = $"?tenantId={tenantId}&businessUnitId={businessUnitId}";
        return GetAsync<IReadOnlyList<SalesOrderListItemDto>>($"/api/sales/orders{qs}", ct);
    }

    public Task<SalesOrderDetailDto?> GetSalesOrderAsync(
        Guid tenantId, Guid salesOrderId, CancellationToken ct = default)
    {
        var qs = $"?tenantId={tenantId}";
        return GetAsync<SalesOrderDetailDto>($"/api/sales/orders/{salesOrderId}{qs}", ct);
    }

    public async Task<Guid?> CreateSalesOrderAsync(
        CreateSalesOrderClientRequest request, CancellationToken ct = default)
    {
        var response = await _http.PostAsJsonAsync("/api/sales/orders", request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        var body = await response.Content.ReadFromJsonAsync<CreateSalesOrderClientResponse>(cancellationToken: ct);
        return body?.SalesOrderId;
    }

    /// <summary>Backfill SO from an already-Accepted quote (idempotent).</summary>
    public async Task CreateSalesOrderFromAcceptedQuoteAsync(
        Guid tenantId,
        Guid businessUnitId,
        Guid quoteId,
        string? orderNumber = null,
        string? buyerTaxRegistrationNumber = null,
        CancellationToken ct = default)
    {
        var response = await _http.PostAsJsonAsync(
            "/api/sales/orders/from-quote",
            new
            {
                tenantId,
                businessUnitId,
                quoteId,
                orderNumber,
                buyerTaxRegistrationNumber
            },
            ct);
        await EnsureSuccessOrThrowAsync(response, ct);
    }

    public async Task ConfirmSalesOrderAsync(
        Guid salesOrderId, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var response = await _http.PutAsJsonAsync(
            $"/api/sales/orders/{salesOrderId}/confirm",
            new { tenantId, businessUnitId },
            ct);
        await EnsureSuccessOrThrowAsync(response, ct);
    }

    public async Task CancelSalesOrderAsync(
        Guid salesOrderId, Guid tenantId, Guid businessUnitId, string reason, CancellationToken ct = default)
    {
        var response = await _http.PutAsJsonAsync(
            $"/api/sales/orders/{salesOrderId}/cancel",
            new { tenantId, businessUnitId, reason },
            ct);
        await EnsureSuccessOrThrowAsync(response, ct);
    }
}

public sealed record CreateSalesOrderClientRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string? OrderNumber,
    Guid? AccountId,
    Guid? ContactId,
    Guid? OpportunityId,
    Guid? SalesRepUserId,
    string? BaseCurrencyCode,
    string? BuyerTaxRegistrationNumber,
    IReadOnlyList<CreateSalesOrderLineClientRequest> Lines);

public sealed record CreateSalesOrderLineClientRequest(
    string Description,
    int Quantity,
    decimal UnitPrice,
    Guid? ProductId = null,
    decimal? TaxAmount = null);

public sealed record CreateSalesOrderClientResponse(Guid SalesOrderId);
