using System;
using System.Collections.Generic;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using IESEnterprise.Platform.SharedKernel.Provenance;

namespace IESEnterprise.McpServer.Services;

/// <summary>
/// HTTP client for IESEnterprise.Api. Sprint 1: optional CurrentProvenance stamps X-Ai-* on writes.
/// </summary>
public sealed partial class McpApiClient(HttpClient httpClient)
{
    /// <summary>
    /// Sprint 1: set by AiToolRegistry for the duration of one InvokeAsync; cleared in finally.
    /// </summary>
    public WriteProvenance? CurrentProvenance { get; set; }

    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<string> PingAsync(string bearerToken, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        using var response = await httpClient.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct);
    }

    private async Task<T?> GetAsync<T>(string bearerToken, string tenantSlug, string url, CancellationToken ct = default) where T : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        AddAuthAndTenantHeaders(request, bearerToken, tenantSlug);
        using var response = await httpClient.SendAsync(request, ct);
        await EnsureSuccessOrThrowWithBodyAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(_json, ct);
    }

    private async Task<TResult> PostAsync<TRequest, TResult>(string bearerToken, string tenantSlug, string url, TRequest request, CancellationToken ct = default)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(request, options: _json) };
        AddAuthAndTenantHeaders(httpRequest, bearerToken, tenantSlug);
        using var response = await httpClient.SendAsync(httpRequest, ct);
        await EnsureSuccessOrThrowWithBodyAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<TResult>(_json, ct))!;
    }

    private async Task PostAsync<TRequest>(string bearerToken, string tenantSlug, string url, TRequest request, CancellationToken ct = default)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(request, options: _json) };
        AddAuthAndTenantHeaders(httpRequest, bearerToken, tenantSlug);
        using var response = await httpClient.SendAsync(httpRequest, ct);
        await EnsureSuccessOrThrowWithBodyAsync(response, ct);
    }

    private async Task PutAsync<TRequest>(string bearerToken, string tenantSlug, string url, TRequest request, CancellationToken ct = default)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(request, options: _json) };
        AddAuthAndTenantHeaders(httpRequest, bearerToken, tenantSlug);
        using var response = await httpClient.SendAsync(httpRequest, ct);
        await EnsureSuccessOrThrowWithBodyAsync(response, ct);
    }

    private async Task<TResult> PutAsync<TRequest, TResult>(string bearerToken, string tenantSlug, string url, TRequest request, CancellationToken ct = default)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(request, options: _json) };
        AddAuthAndTenantHeaders(httpRequest, bearerToken, tenantSlug);
        using var response = await httpClient.SendAsync(httpRequest, ct);
        await EnsureSuccessOrThrowWithBodyAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<TResult>(_json, ct))!;
    }

    private void AddAuthAndTenantHeaders(HttpRequestMessage request, string bearerToken, string tenantSlug)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        if (!string.IsNullOrWhiteSpace(tenantSlug))
            request.Headers.TryAddWithoutValidation("X-Tenant-Slug", tenantSlug);

        var provenance = CurrentProvenance;
        if (provenance is null)
            return;

        if (!string.IsNullOrWhiteSpace(provenance.Origin))
            request.Headers.TryAddWithoutValidation("X-Change-Origin", provenance.Origin);
        if (provenance.CorrelationId is { } cid && cid != Guid.Empty)
            request.Headers.TryAddWithoutValidation("X-Ai-Correlation-Id", cid.ToString("D"));
        if (provenance.Path is { } path)
            request.Headers.TryAddWithoutValidation("X-Ai-Path", path.ToString());
        if (!string.IsNullOrWhiteSpace(provenance.Feature))
            request.Headers.TryAddWithoutValidation("X-Ai-Feature", provenance.Feature);
        if (provenance.RequestedByUserId is { } req && req != Guid.Empty)
            request.Headers.TryAddWithoutValidation("X-Ai-Requested-By", req.ToString("D"));
        if (provenance.ApprovedByUserId is { } appr && appr != Guid.Empty)
            request.Headers.TryAddWithoutValidation("X-Ai-Approved-By", appr.ToString("D"));
        if (provenance.ParentCorrelationId is { } parent && parent != Guid.Empty)
            request.Headers.TryAddWithoutValidation("X-Ai-Parent-Correlation-Id", parent.ToString("D"));
    }

    private static async Task EnsureSuccessOrThrowWithBodyAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;
        var body = await response.Content.ReadAsStringAsync(ct);
        var errors = new List<string>();
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("errors", out var errorsElement) && errorsElement.ValueKind == JsonValueKind.Array)
                errors.AddRange(errorsElement.EnumerateArray().Select(e => e.GetString()).Where(s => s is not null)!);
        }
        catch (JsonException) { }
        if (errors.Count == 0 && !string.IsNullOrWhiteSpace(body))
            errors.Add(body.Trim('"'));
        throw new McpApiCallException((int)response.StatusCode, errors.Count > 0 ? errors : ["Request failed with no error detail returned."]);
    }

    private static string BuildQueryString(params (string Key, string? Value)[] parameters)
    {
        var present = parameters.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToList();
        return present.Count == 0 ? string.Empty : "?" + string.Join("&", present.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));
    }

    // NOTE: Full CRM/Sales method surface restored from local APPLIED copy if truncated.
    // Core write path used by AI tools:
    public Task<Guid> CreateLeadAsync(string bearerToken, string tenantSlug, CreateLeadRequest request, CancellationToken ct = default) =>
        PostAsync<CreateLeadRequest, Guid>(bearerToken, tenantSlug, "/api/crm/leads", request, ct);

    public Task<Guid> ConvertLeadAsync(string bearerToken, string tenantSlug, Guid leadId, ConvertLeadRequest request, CancellationToken ct = default) =>
        PutAsync<ConvertLeadRequest, Guid>(bearerToken, tenantSlug, $"/api/crm/leads/{leadId}/convert", request, ct);

    public Task SetLeadQualificationDetailsAsync(string bearerToken, string tenantSlug, Guid tenantId, Guid leadId, SetLeadQualificationDetailsRequest request, CancellationToken ct = default) =>
        PutAsync(bearerToken, tenantSlug, $"/api/crm/leads/{leadId}/qualification?tenantId={tenantId}", request, ct);

    public Task AdvanceOpportunityStageAsync(string bearerToken, string tenantSlug, Guid opportunityId, AdvanceStageRequest request, CancellationToken ct = default) =>
        PutAsync(bearerToken, tenantSlug, $"/api/crm/opportunities/{opportunityId}/advance-stage", request, ct);
}
