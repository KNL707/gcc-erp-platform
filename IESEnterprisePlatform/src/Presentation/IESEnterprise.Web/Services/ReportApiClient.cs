using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using IESEnterprise.Web.Auth;
using IESEnterprise.Web.Models;

namespace IESEnterprise.Web.Services;

/// <summary>
/// Thin client for /api/reports/* endpoints.
/// Kept separate from the monolithic ApiClient to reduce merge conflicts (RPT-D).
/// Attaches the tenant header and bearer token per request, exactly like ApiClient.AddTenantHeader.
/// </summary>
public sealed class ReportApiClient
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _http;
    private readonly TenantSlugAccessor _slugAccessor;
    private readonly BearerTokenAccessor _tokenAccessor;

    public ReportApiClient(
        HttpClient http,
        TenantSlugAccessor slugAccessor,
        BearerTokenAccessor tokenAccessor)
    {
        _http = http;
        _slugAccessor = slugAccessor;
        _tokenAccessor = tokenAccessor;
    }

    public async Task<IReadOnlyList<ReportCatalogItemDto>> GetCatalogAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        using var request = CreateRequest(HttpMethod.Get, $"/api/reports/catalog?tenantId={tenantId}&businessUnitId={businessUnitId}");
        using var response = await _http.SendAsync(request, ct);
        await EnsureSuccessAsync(response, ct);

        var list = await response.Content
            .ReadFromJsonAsync<List<ReportCatalogItemDto>>(JsonOpts, ct);

        return list ?? [];
    }

    public async Task<ReportResultDto?> RunAsync(
        string key, ReportRunRequestDto body, CancellationToken ct = default)
    {
        using var request = CreateRequest(
            HttpMethod.Post,
            $"/api/reports/{Uri.EscapeDataString(key)}/run",
            JsonContent.Create(body, options: JsonOpts));
        using var response = await _http.SendAsync(request, ct);
        await EnsureSuccessAsync(response, ct);

        return await response.Content.ReadFromJsonAsync<ReportResultDto>(JsonOpts, ct);
    }

    public async Task<ReportExportResult> ExportAsync(
        string key,
        string format,
        ReportRunRequestDto body,
        CancellationToken ct = default)
    {
        using var request = CreateRequest(
            HttpMethod.Post,
            $"/api/reports/{Uri.EscapeDataString(key)}/export?format={Uri.EscapeDataString(format)}",
            JsonContent.Create(body, options: JsonOpts));
        using var response = await _http.SendAsync(request, ct);
        await EnsureSuccessAsync(response, ct);

        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        var contentType = response.Content.Headers.ContentType?.ToString()
            ?? "application/octet-stream";
        var fileName = response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
            ?? $"{key}.{format}";

        return new ReportExportResult(bytes, contentType, fileName);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private HttpRequestMessage CreateRequest(HttpMethod method, string url, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, url) { Content = content };

        var slug = _slugAccessor.Slug;
        if (!string.IsNullOrWhiteSpace(slug))
            request.Headers.TryAddWithoutValidation("X-Tenant-Slug", slug);

        var token = _tokenAccessor.Token;
        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return request;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;

        // The named "api" client has AllowAutoRedirect = false, so a redirect surfaces here.
        if ((int)response.StatusCode is >= 300 and < 400)
            throw new InvalidOperationException(
                $"Request was redirected to '{response.Headers.Location}' — tenant or sign-in could not be resolved.");

        if (response.StatusCode == System.Net.HttpStatusCode.Forbidden)
            throw new UnauthorizedAccessException(await ReadDetailAsync(response, ct)
                ?? "You do not have permission to run this report.");

        throw new InvalidOperationException(
            await ReadDetailAsync(response, ct)
            ?? $"Request failed ({(int)response.StatusCode} {response.ReasonPhrase}).");
    }

    // Reads either { "detail": "..." } (global exception handler) or { "error": "..." } (report 403s)
    // or plain text; never throws.
    private static async Task<string?> ReadDetailAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var text = await response.Content.ReadAsStringAsync(ct);
            if (string.IsNullOrWhiteSpace(text)) return null;
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var name in new[] { "detail", "error" })
                    if (doc.RootElement.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String)
                        return v.GetString();
            }
            return text.Length > 300 ? text[..300] : text;
        }
        catch
        {
            return null;
        }
    }
}