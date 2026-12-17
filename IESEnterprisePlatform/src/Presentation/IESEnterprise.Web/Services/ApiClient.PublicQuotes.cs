using IESEnterprise.SalesManagement.Application.Commands;
using System.Net.Http.Json;

namespace IESEnterprise.Web.Services;

/// <summary>SLS-12 — public quote + staff public-link HTTP methods (partial ApiClient).</summary>
public sealed partial class ApiClient
{
    public async Task<PublicQuoteDto?> GetPublicQuoteAsync(
        string tenantSlug, string token, CancellationToken ct = default)
    {
        var slug = Uri.EscapeDataString(tenantSlug);
        var tok = Uri.EscapeDataString(token);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/public/t/{slug}/quotes/{tok}");
        request.Headers.TryAddWithoutValidation("X-Tenant-Slug", tenantSlug);
        var response = await _http.SendAsync(request, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;
        await EnsureSuccessOrThrowAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<PublicQuoteDto>(_json, ct);
    }

    public async Task AcceptPublicQuoteAsync(
        string tenantSlug, string token, string? buyerDisplayName, CancellationToken ct = default)
    {
        var slug = Uri.EscapeDataString(tenantSlug);
        var tok = Uri.EscapeDataString(token);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/public/t/{slug}/quotes/{tok}/accept")
        {
            Content = JsonContent.Create(new { buyerDisplayName }, options: _json)
        };
        request.Headers.TryAddWithoutValidation("X-Tenant-Slug", tenantSlug);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
    }

    public async Task RejectPublicQuoteAsync(
        string tenantSlug, string token, string? reason, CancellationToken ct = default)
    {
        var slug = Uri.EscapeDataString(tenantSlug);
        var tok = Uri.EscapeDataString(token);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/public/t/{slug}/quotes/{tok}/reject")
        {
            Content = JsonContent.Create(new { reason }, options: _json)
        };
        request.Headers.TryAddWithoutValidation("X-Tenant-Slug", tenantSlug);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
    }

    /// <summary>Staff: mint/re-mint; plaintext Token returned once. Prefer Web path for sharing.</summary>
    public async Task<QuotePublicLinkDto?> IssueQuotePublicLinkAsync(
        Guid tenantId, Guid businessUnitId, Guid quoteId, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/sales/quotes/{quoteId}/public-link")
        {
            Content = JsonContent.Create(new { tenantId, businessUnitId }, options: _json)
        };
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<QuotePublicLinkDto>(_json, ct);
    }

    public Task<QuotePublicLinkDto?> GetQuotePublicLinkStatusAsync(
        Guid tenantId, Guid businessUnitId, Guid quoteId, CancellationToken ct = default)
    {
        var qs = $"?tenantId={tenantId}&businessUnitId={businessUnitId}";
        return GetAsync<QuotePublicLinkDto>($"/api/sales/quotes/{quoteId}/public-link{qs}", ct);
    }
}
