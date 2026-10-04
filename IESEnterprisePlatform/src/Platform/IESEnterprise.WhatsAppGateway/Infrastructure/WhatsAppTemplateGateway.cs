using System.Net.Http.Json;
using System.Text.Json.Serialization;
using IESEnterprise.WhatsAppGateway.Domain;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.WhatsAppGateway.Infrastructure;

/// <summary>
/// TPL-1 (list-template portion only) � Meta Graph API client for the
/// /message_templates list edge. Does NOT cover template_analytics
/// (separate edge, =10-ID batching, is_enabled_for_insights gating) �
/// that's TPL-5's concern, not needed for TPL-4's grid.
///
/// ASSUMED � no existing WhatsAppGateway HTTP client file was sent this
/// session. HttpClient wiring below follows ApiClient.cs's confirmed
/// pattern (named client via IHttpClientFactory, auth header per-request).
/// If this project already has a named Meta HttpClient registration under
/// a different name, replace HttpClientName below � do not register a
/// second one.
/// </summary>
public interface IWhatsAppTemplateGateway
{
    Task<WhatsAppTemplateListResult> ListTemplatesAsync(
        string wabaId, string accessToken, string? afterCursor, int limit,
        CancellationToken ct = default);
}

public sealed record WhatsAppTemplateListResult(
    IReadOnlyList<WhatsAppTemplateSummary> Items,
    string? NextCursor,
    string? PreviousCursor);

public sealed record WhatsAppTemplateSummary(
    string Id,
    string Name,
    string Category,   // MARKETING | UTILITY | AUTHENTICATION
    string Language,   // e.g. "en_US" � NOT "en"; this exact mismatch is
                       // cited in the addendum as a prior real incident
    string Status);     // APPROVED | PENDING | REJECTED | ...

public sealed class MetaWhatsAppTemplateGateway(
    IHttpClientFactory httpClientFactory,
    ILogger<MetaWhatsAppTemplateGateway> logger) : IWhatsAppTemplateGateway
{
    // ASSUMED � name invented, no existing registration confirmed.
    private const string HttpClientName = "meta-graph";
    // ASSUMED � pin to whatever this Meta App is actually configured
    // against; not confirmed from any file this session.
    private const string GraphApiVersion = "v21.0";

    public async Task<WhatsAppTemplateListResult> ListTemplatesAsync(
        string wabaId, string accessToken, string? afterCursor, int limit,
        CancellationToken ct = default)
    {
        var http = httpClientFactory.CreateClient(HttpClientName);
        http.BaseAddress ??= new Uri($"https://graph.facebook.com/{GraphApiVersion}/");

        // Endpoint shape per addendum �2 item 1 � GET /<WABA_ID>/message_templates,
        // NOT the dotted ?fields=X.start().end() filter syntax used by sibling
        // analytics edges. Cursor param is "after", confirmed �2 item 10.
        var url = $"{wabaId}/message_templates?fields=id,name,category,language,status&limit={limit}"
                 + (string.IsNullOrEmpty(afterCursor) ? "" : $"&after={Uri.EscapeDataString(afterCursor)}");

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new("Bearer", accessToken);

        var response = await SendWithRetryOn80008Async(http, request, ct);

        // Matches MetaWhatsAppBusinessProvider.SendMessageAsync's existing
        // pattern — log the body server-side (Meta errors are small JSON,
        // safe to log in full here; this endpoint has no recipient PII the
        // way a send request does), throw a message with no body attached
        // so nothing sensitive reaches exception telemetry. Response is
        // already buffered (SendAsync's default HttpCompletionOption is
        // ResponseContentRead), so SendWithRetryOn80008Async's own
        // ReadAsStringAsync call above does not exhaust this read.
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            logger.LogWarning(
                "WhatsApp template list failed for WABA {WabaId}: {StatusCode} {Body}",
                wabaId, response.StatusCode, errorBody);
            throw new WhatsAppGatewayException(
                $"Meta WhatsApp Cloud API rejected the template list request for WABA '{wabaId}' " +
                $"({(int)response.StatusCode} {response.StatusCode}). See logs for the response body.");
        }

        var payload = await response.Content.ReadFromJsonAsync<MetaTemplateListResponse>(cancellationToken: ct)
            ?? new MetaTemplateListResponse([], null);

        return new WhatsAppTemplateListResult(
            payload.Data.Select(d => new WhatsAppTemplateSummary(d.Id, d.Name, d.Category, d.Language, d.Status)).ToList(),
            NextCursor: payload.Paging?.Cursors?.After,
            PreviousCursor: payload.Paging?.Cursors?.Before);
    }

    // Addendum �2 item 9 / �3 TPL-1 � 80008 is the one documented failure
    // mode Meta confirms happens but never quantifies (no published
    // per-app ceiling). One retry, fixed 2s backoff. Deliberately simple
    // pending the spike's real findings on this app's actual tier � NOT
    // a final retry policy.
    private async Task<HttpResponseMessage> SendWithRetryOn80008Async(
        HttpClient http, HttpRequestMessage request, CancellationToken ct)
    {
        var response = await http.SendAsync(request, ct);
        if (response.IsSuccessStatusCode) return response;

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!body.Contains("\"code\":80008")) return response;

        logger.LogWarning("Meta Graph API rate limit (80008) � retrying once after backoff");
        await Task.Delay(TimeSpan.FromSeconds(2), ct);

        using var retry = new HttpRequestMessage(request.Method, request.RequestUri);
        foreach (var h in request.Headers) retry.Headers.TryAddWithoutValidation(h.Key, h.Value);
        return await http.SendAsync(retry, ct);
    }

    private sealed record MetaTemplateListResponse(
        [property: JsonPropertyName("data")] IReadOnlyList<MetaTemplateData> Data,
        [property: JsonPropertyName("paging")] MetaPaging? Paging);

    private sealed record MetaTemplateData(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("category")] string Category,
        [property: JsonPropertyName("language")] string Language,
        [property: JsonPropertyName("status")] string Status);

    private sealed record MetaPaging([property: JsonPropertyName("cursors")] MetaCursors? Cursors);

    private sealed record MetaCursors(
        [property: JsonPropertyName("before")] string? Before,
        [property: JsonPropertyName("after")] string? After);
}