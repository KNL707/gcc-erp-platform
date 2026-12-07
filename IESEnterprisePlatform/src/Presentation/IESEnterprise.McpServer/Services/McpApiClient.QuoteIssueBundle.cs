namespace IESEnterprise.McpServer.Services;

/// <summary>P6 Quote Assistant — issue (not approve) and add bundle.</summary>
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
