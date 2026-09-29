using System.Net.Http.Json;
using System.Text.Json;
using IESEnterprise.Web.Models;

namespace IESEnterprise.Web.Services;

/// <summary>
/// Thin client for /api/reports/* endpoints.
/// Kept separate from the monolithic ApiClient to reduce merge conflicts (RPT-D).
/// </summary>
public sealed class ReportApiClient
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;

    public ReportApiClient(HttpClient http) => _http = http;

    public async Task<IReadOnlyList<ReportCatalogItemDto>> GetCatalogAsync(
        Guid tenantId, CancellationToken ct = default)
    {
        var list = await _http.GetFromJsonAsync<List<ReportCatalogItemDto>>(
            $"api/reports/catalog?tenantId={tenantId}", JsonOpts, ct);
        return list ?? [];
    }

    public async Task<ReportResultDto?> RunAsync(
        string key, ReportRunRequestDto request, CancellationToken ct = default)
    {
        var response = await _http.PostAsJsonAsync(
            $"api/reports/{Uri.EscapeDataString(key)}/run", request, ct);

        if (response.StatusCode == System.Net.HttpStatusCode.Forbidden)
            throw new UnauthorizedAccessException(
                await response.Content.ReadAsStringAsync(ct));

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ReportResultDto>(JsonOpts, ct);
    }

    public async Task<ReportExportResult> ExportAsync(
        string key,
        string format,
        ReportRunRequestDto request,
        CancellationToken ct = default)
    {
        var response = await _http.PostAsJsonAsync(
            $"api/reports/{Uri.EscapeDataString(key)}/export?format={Uri.EscapeDataString(format)}",
            request, ct);

        if (response.StatusCode == System.Net.HttpStatusCode.Forbidden)
            throw new UnauthorizedAccessException(
                await response.Content.ReadAsStringAsync(ct));

        response.EnsureSuccessStatusCode();

        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        var contentType = response.Content.Headers.ContentType?.ToString()
            ?? "application/octet-stream";
        var fileName = response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
            ?? $"{key}.{format}";

        return new ReportExportResult(bytes, contentType, fileName);
    }
}
