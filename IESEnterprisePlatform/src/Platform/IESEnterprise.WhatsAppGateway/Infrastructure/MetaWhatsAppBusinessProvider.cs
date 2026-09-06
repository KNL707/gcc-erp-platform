using System.Net.Http.Json;
using System.Text.Json.Serialization;
using IESEnterprise.WhatsAppGateway.Domain;
using IESEnterprise.WhatsAppGateway.Domain.Ports;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.WhatsAppGateway.Infrastructure;

/// <summary>
/// Meta WhatsApp Cloud API implementation of IWhatsAppProvider. Confirmed
/// BSP choice for this project (Productivity Gap Closure Plan, Track 5).
///
/// GRAPH API VERSION — deliberately NOT hardcoded as a literal in the URL.
/// As of this session (search-confirmed), Meta is on Graph API v26.0 with
/// new versions shipping roughly quarterly and old ones deprecated on a
/// rolling ~2-year window. Hardcoding a version number here would silently
/// go stale. The version is read from configuration
/// (WhatsAppGateway:GraphApiVersion) with a conservative, still-supported
/// default — CONFIRM the current minimum-supported version against
/// https://developers.facebook.com/docs/graph-api/changelog before first
/// production use, and again periodically; do not treat the default below
/// as a permanent value.
/// </summary>
public sealed class MetaWhatsAppBusinessProvider(
    IHttpClientFactory httpClientFactory,
    WhatsAppTenantConfigResolver configResolver,
    Microsoft.Extensions.Configuration.IConfiguration configuration,
    ILogger<MetaWhatsAppBusinessProvider> logger) : IWhatsAppProvider
{
    private const string HttpClientName = "MetaWhatsAppCloudApi";

    public async Task<string> SendMessageAsync(
        string tenantSlug, string toPhoneE164, string body, CancellationToken ct = default)
    {
        var config = await configResolver.ResolveAsync(tenantSlug, ct);
        var apiVersion = configuration["WhatsAppGateway:GraphApiVersion"] ?? "v21.0";
        // v21.0 chosen as the conservative default specifically because it
        // is confirmed (as of this session) to still be a stable, widely-
        // documented version — NOT because it is the newest. Prefer
        // setting WhatsAppGateway:GraphApiVersion explicitly in config
        // rather than relying on this fallback.

        var http = httpClientFactory.CreateClient(HttpClientName);
        http.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", config.AccessToken);

        var requestUri = $"https://graph.facebook.com/{apiVersion}/{config.PhoneNumberId}/messages";
        var payload = new MetaSendMessageRequest(
            MessagingProduct: "whatsapp",
            To: toPhoneE164,
            Type: "text",
            Text: new MetaTextBody(body));

        using var response = await http.PostAsJsonAsync(requestUri, payload, ct);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            logger.LogWarning(
                "WhatsApp send failed for tenant {TenantSlug}: {StatusCode} {Body}",
                tenantSlug, response.StatusCode, errorBody);
            throw new WhatsAppGatewayException(
                $"Meta WhatsApp Cloud API rejected the send for tenant '{tenantSlug}' " +
                $"({(int)response.StatusCode} {response.StatusCode}). See logs for the response body — " +
                "not included in this exception message to avoid leaking recipient PII into exception " +
                "telemetry/error-tracking pipelines.");
        }

        var result = await response.Content.ReadFromJsonAsync<MetaSendMessageResponse>(ct)
            ?? throw new WhatsAppGatewayException(
                $"Meta returned a 2xx response with an unparseable body for tenant '{tenantSlug}'.");

        var messageId = result.Messages.FirstOrDefault()?.Id
            ?? throw new WhatsAppGatewayException(
                $"Meta's response for tenant '{tenantSlug}' contained no message ID — " +
                "unexpected shape, response parsed but 'messages' array was empty.");

        return messageId;
    }

    public Task<WhatsAppDeliveryStatus> GetDeliveryStatusAsync(
        string tenantSlug, string providerMessageId, CancellationToken ct = default)
    {
        // Deliberately not implemented — see the interface doc comment on
        // IWhatsAppProvider.GetDeliveryStatusAsync for the full explanation.
        // Meta's WhatsApp Cloud API does not expose a REST endpoint to poll
        // a message's status by ID; status only arrives via webhook
        // (WA-3). Throwing here rather than faking a call that would 404
        // against a nonexistent endpoint, or worse, silently return a
        // wrong/stale status.
        throw new NotSupportedException(
            "Meta's WhatsApp Cloud API does not support polling delivery status by message ID. " +
            "Delivery/read status is only available via webhook callbacks (see WA-3's webhook " +
            "receiver) — read the persisted status from there instead of calling this method.");
    }

    // ── Meta wire-format DTOs — internal, not exposed outside this file ──

    private sealed record MetaSendMessageRequest(
        [property: JsonPropertyName("messaging_product")] string MessagingProduct,
        [property: JsonPropertyName("to")] string To,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("text")] MetaTextBody Text);

    private sealed record MetaTextBody(
        [property: JsonPropertyName("body")] string Body);

    private sealed record MetaSendMessageResponse(
        [property: JsonPropertyName("messages")] IReadOnlyList<MetaMessageIdEntry> Messages);

    private sealed record MetaMessageIdEntry(
        [property: JsonPropertyName("id")] string Id);
}