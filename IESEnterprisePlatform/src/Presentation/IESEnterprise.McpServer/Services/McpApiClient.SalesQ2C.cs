namespace IESEnterprise.McpServer.Services;

/// <summary>
/// SLS-13 — Quote-to-Cash agent HTTP surface.
/// Approve is intentionally absent (human-only discount authority).
/// </summary>
public sealed partial class McpApiClient
{
    public Task IssueQuoteAsync(
        string bearerToken, string tenantSlug, Guid quoteId, IssueQuoteRequest request,
        CancellationToken ct = default) =>
        PutAsync(bearerToken, tenantSlug, $"/api/sales/quotes/{quoteId}/issue", request, ct);

    public Task AddBundleToQuoteAsync(
        string bearerToken, string tenantSlug, Guid quoteId, AddBundleToQuoteRequest request,
        CancellationToken ct = default) =>
        PostAsync(bearerToken, tenantSlug, $"/api/sales/quotes/{quoteId}/bundles", request, ct);

    public Task<QuotePublicLinkDto?> IssueQuotePublicLinkAsync(
        string bearerToken, string tenantSlug, Guid quoteId, IssuePublicLinkRequest request,
        CancellationToken ct = default) =>
        PostAsync<IssuePublicLinkRequest, QuotePublicLinkDto>(
            bearerToken, tenantSlug, $"/api/sales/quotes/{quoteId}/public-link", request, ct);

    public Task<IReadOnlyList<SalesOrderListItemDto>?> ListSalesOrdersAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid businessUnitId,
        CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<SalesOrderListItemDto>>(
            bearerToken, tenantSlug,
            $"/api/sales/orders?tenantId={tenantId}&businessUnitId={businessUnitId}", ct);

    public Task<SalesOrderDetailDto?> GetSalesOrderAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid salesOrderId,
        CancellationToken ct = default) =>
        GetAsync<SalesOrderDetailDto>(
            bearerToken, tenantSlug,
            $"/api/sales/orders/{salesOrderId}?tenantId={tenantId}", ct);

    public Task ConfirmSalesOrderAsync(
        string bearerToken, string tenantSlug, Guid salesOrderId, SalesOrderActionRequest request,
        CancellationToken ct = default) =>
        PutAsync(bearerToken, tenantSlug, $"/api/sales/orders/{salesOrderId}/confirm", request, ct);
}

public sealed record IssueQuoteRequest(Guid TenantId, Guid BusinessUnitId);

public sealed record AddBundleToQuoteRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ProductBundleId,
    Guid PriceBookId,
    int Quantity,
    IReadOnlyList<Guid>? SelectedOptionalComponentIds = null,
    string? GroupName = null);

public sealed record IssuePublicLinkRequest(Guid TenantId, Guid BusinessUnitId);

public sealed record QuotePublicLinkDto(
    string? Token,
    string? Path,
    DateTimeOffset? IssuedAt,
    bool HasToken);

public sealed record SalesOrderActionRequest(Guid TenantId, Guid BusinessUnitId);

public sealed record SalesOrderListItemDto(
    Guid Id,
    string OrderNumber,
    string Status,
    Guid? SourceQuoteId,
    decimal Subtotal,
    decimal TotalTax,
    decimal GrandTotal,
    string? BaseCurrencyCode,
    DateTimeOffset CreatedAt);

public sealed record SalesOrderLineDto(
    Guid Id,
    string Description,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal,
    decimal? TaxAmount,
    Guid? ProductId);

public sealed record SalesOrderDetailDto(
    Guid Id,
    string OrderNumber,
    string Status,
    Guid? SourceQuoteId,
    decimal Subtotal,
    decimal TotalTax,
    decimal GrandTotal,
    string? BaseCurrencyCode,
    DateTimeOffset CreatedAt,
    IReadOnlyList<SalesOrderLineDto> Lines);
