using IESEnterprise.SalesManagement.Application.Queries;
using System.Net.Http.Json;

namespace IESEnterprise.Web.Services;

/// <summary>
/// SLS-11 — SalesOrder list/detail/confirm/cancel HTTP methods.
/// Requires <c>public sealed partial class ApiClient</c> in ApiClient.cs.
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
