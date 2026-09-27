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
///
/// MULTI-NUMBER CHANGE (this session): both send methods now resolve
/// credentials via (tenantSlug, businessUnitId) instead of tenantSlug
/// alone — see WhatsAppTenantConfigResolver for the BU-then-tenant-default
/// fallback behavior. No change to the actual Graph API call shape itself;
/// only WHICH PhoneNumberId/AccessToken pair gets resolved changes.
/// </summary>
public sealed class MetaWhatsAppBusinessProvider(
    IHttpClientFactory httpClientFactory,
    WhatsAppTenantConfigResolver configResolver,
    Microsoft.Extensions.Configuration.IConfiguration configuration,
    ILogger<MetaWhatsAppBusinessProvider> logger) : IWhatsAppProvider
{
    private const string HttpClientName = "MetaWhatsAppCloudApi";

    public async Task<string> SendMessageAsync(
        string tenantSlug, Guid businessUnitId, string toPhoneE164, string body, CancellationToken ct = default)
    {
        var config = await configResolver.ResolveAsync(tenantSlug, businessUnitId, ct);
        var apiVersion = GraphApiVersion();

        var http = CreateAuthorizedClient(config.AccessToken);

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
                "WhatsApp send failed for tenant {TenantSlug}, BU {BusinessUnitId}: {StatusCode} {Body}",
                tenantSlug, businessUnitId, response.StatusCode, errorBody);
            throw new WhatsAppGatewayException(
                $"Meta WhatsApp Cloud API rejected the send for tenant '{tenantSlug}' " +
                $"(business unit '{businessUnitId}') ({(int)response.StatusCode} {response.StatusCode}). " +
                "See logs for the response body — not included in this exception message to avoid " +
                "leaking recipient PII into exception telemetry/error-tracking pipelines.");
        }

        var result = await ParseMessageIdResponseAsync(response, tenantSlug, ct);
        return result;
    }

    /// <summary>
    /// Template-based send — the compliant path for bulk/campaign WhatsApp
    /// messages (WA-4 Part 2). See IWhatsAppProvider's doc comment for the
    /// full rationale on why this exists as a separate method from
    /// SendMessageAsync rather than a parameter on it: the two produce
    /// structurally different Meta API payloads ("type": "text" vs
    /// "type": "template"), and conflating them into one method with a
    /// branching parameter would obscure that they are not
    /// interchangeable — one is legal for 1:1 replies, the other is
    /// required for everything else.
    /// </summary>
    public async Task<string> SendTemplateMessageAsync(
        string tenantSlug, Guid businessUnitId, string toPhoneE164, string templateName, string languageCode,
        IReadOnlyList<string> bodyParameters, CancellationToken ct = default)
    {
        var config = await configResolver.ResolveAsync(tenantSlug, businessUnitId, ct);
        var apiVersion = GraphApiVersion();

        var http = CreateAuthorizedClient(config.AccessToken);

        var requestUri = $"https://graph.facebook.com/{apiVersion}/{config.PhoneNumberId}/messages";

        // A template with zero variables has no "components" array at all —
        // sending an empty array is NOT equivalent and some template
        // configurations reject it, so this is genuinely null, not [].
        MetaTemplateComponent[]? components = bodyParameters.Count > 0
            ? [new MetaTemplateComponent(
                  "body",
                  bodyParameters.Select(p => new MetaTemplateParameter("text", p)).ToArray())]
            : null;

        var payload = new MetaSendTemplateRequest(
            MessagingProduct: "whatsapp",
            To: toPhoneE164,
            Type: "template",
            Template: new MetaTemplateRef(templateName, new MetaTemplateLanguage(languageCode), components));

        using var response = await http.PostAsJsonAsync(requestUri, payload, ct);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            logger.LogWarning(
                "WhatsApp template send failed for tenant {TenantSlug}, BU {BusinessUnitId}, " +
                "template '{TemplateName}' ({LanguageCode}): {StatusCode} {Body}",
                tenantSlug, businessUnitId, templateName, languageCode, response.StatusCode, errorBody);
            throw new WhatsAppGatewayException(
                $"Meta WhatsApp Cloud API rejected the template send ('{templateName}', '{languageCode}') " +
                $"for tenant '{tenantSlug}' (business unit '{businessUnitId}') " +
                $"({(int)response.StatusCode} {response.StatusCode}). A common cause is the template not " +
                "being in Approved/Active status on the WhatsApp Business Account this BU's number belongs " +
                "to, a mismatched language code, or a body-parameter count that doesn't match the " +
                "template's actual number of placeholders. See logs for the full response.");
        }

        return await ParseMessageIdResponseAsync(response, tenantSlug, ct);
    }

    public Task<WhatsAppDeliveryStatus> GetDeliveryStatusAsync(
        string tenantSlug, string providerMessageId, CancellationToken ct = default)
    {
        // Deliberately not implemented — see the interface doc comment on
        // IWhatsAppProvider.GetDeliveryStatusAsync for the full explanation.
        // Meta's WhatsApp Cloud API does not support polling delivery status
        // by message ID. Delivery/read status is only available via
        // webhook callbacks (see WA-3's webhook receiver) — read the
        // persisted status from there instead of calling this method.
        throw new NotSupportedException(
            "Meta's WhatsApp Cloud API does not support polling delivery status by message ID. " +
            "Delivery/read status is only available via webhook callbacks (see WA-3's webhook " +
            "receiver) — read the persisted status from there instead of calling this method.");
    }

    // ── Shared helpers ───────────────────────────────────────────────────

    private string GraphApiVersion() =>
        // v21.0 chosen as the conservative default specifically because it
        // is confirmed (as of this session) to still be a stable, widely-
        // documented version — NOT because it is the newest. Prefer
        // setting WhatsAppGateway:GraphApiVersion explicitly in config
        // rather than relying on this fallback.
        configuration["WhatsAppGateway:GraphApiVersion"] ?? "v21.0";

    private HttpClient CreateAuthorizedClient(string accessToken)
    {
        var http = httpClientFactory.CreateClient(HttpClientName);
        http.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        return http;
    }

    private async Task<string> ParseMessageIdResponseAsync(
        HttpResponseMessage response, string tenantSlug, CancellationToken ct)
    {
        var result = await response.Content.ReadFromJsonAsync<MetaSendMessageResponse>(ct)
            ?? throw new WhatsAppGatewayException(
                $"Meta returned a 2xx response with an unparseable body for tenant '{tenantSlug}'.");

        return result.Messages.FirstOrDefault()?.Id
            ?? throw new WhatsAppGatewayException(
                $"Meta's response for tenant '{tenantSlug}' contained no message ID — " +
                "unexpected shape, response parsed but 'messages' array was empty.");
    }

    // ── Meta wire-format DTOs — internal, not exposed outside this file ──

    private sealed record MetaSendMessageRequest(
        [property: JsonPropertyName("messaging_product")] string MessagingProduct,
        [property: JsonPropertyName("to")] string To,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("text")] MetaTextBody Text);

    private sealed record MetaTextBody(
        [property: JsonPropertyName("body")] string Body);

    // WA-4 Part 2 — template-send request shape, structurally different
    // from the freeform "text" shape above (that's the whole reason this
    // is a separate set of DTOs, not a reused/extended one).
    private sealed record MetaSendTemplateRequest(
        [property: JsonPropertyName("messaging_product")] string MessagingProduct,
        [property: JsonPropertyName("to")] string To,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("template")] MetaTemplateRef Template);

    private sealed record MetaTemplateRef(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("language")] MetaTemplateLanguage Language,
        [property: JsonPropertyName("components")] MetaTemplateComponent[]? Components);

    private sealed record MetaTemplateLanguage(
        [property: JsonPropertyName("code")] string Code);

    private sealed record MetaTemplateComponent(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("parameters")] MetaTemplateParameter[] Parameters);

    private sealed record MetaTemplateParameter(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("text")] string Text);

    private sealed record MetaSendMessageResponse(
        [property: JsonPropertyName("messages")] IReadOnlyList<MetaMessageIdEntry> Messages);

    private sealed record MetaMessageIdEntry(
        [property: JsonPropertyName("id")] string Id);
}