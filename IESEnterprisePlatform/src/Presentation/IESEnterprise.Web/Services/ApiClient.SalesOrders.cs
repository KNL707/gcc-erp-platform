using IESEnterprise.SalesManagement.Application.Queries;

namespace IESEnterprise.Web.Services;

/// <summary>
/// SLS-11 — SalesOrder HTTP methods. Requires <c>public sealed partial class ApiClient</c>.
/// Must use authenticated helpers (AddTenantHeader) — never bare PostAsJsonAsync (302 to login).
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
        var body = await PostClassAsync<CreateSalesOrderClientRequest, CreateSalesOrderClientResponse>(
            "/api/sales/orders", request, ct);
        return body?.SalesOrderId;
    }

    public Task CreateSalesOrderFromAcceptedQuoteAsync(
        Guid tenantId,
        Guid businessUnitId,
        Guid quoteId,
        string? orderNumber = null,
        string? buyerTaxRegistrationNumber = null,
        CancellationToken ct = default) =>
        PostAsync(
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

    public Task ConfirmSalesOrderAsync(
        Guid salesOrderId, Guid tenantId, Guid businessUnitId, CancellationToken ct = default) =>
        PutAsync(
            $"/api/sales/orders/{salesOrderId}/confirm",
            new { tenantId, businessUnitId },
            ct);

    public Task CancelSalesOrderAsync(
        Guid salesOrderId, Guid tenantId, Guid businessUnitId, string reason, CancellationToken ct = default) =>
        PutAsync(
            $"/api/sales/orders/{salesOrderId}/cancel",
            new { tenantId, businessUnitId, reason },
            ct);

    /// <summary>SLS-23 — link Draft order to a contract for call-off on Confirm.</summary>
    public Task AssignSalesContractAsync(
        Guid salesOrderId, Guid tenantId, Guid businessUnitId, Guid salesContractId,
        CancellationToken ct = default) =>
        PutAsync(
            $"/api/sales/orders/{salesOrderId}/assign-contract",
            new { tenantId, businessUnitId, salesContractId },
            ct);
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
