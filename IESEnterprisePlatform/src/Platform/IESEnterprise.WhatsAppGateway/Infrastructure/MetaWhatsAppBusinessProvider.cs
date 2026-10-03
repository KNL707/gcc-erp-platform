using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IESEnterprise.WhatsAppGateway.Domain;
using IESEnterprise.WhatsAppGateway.Domain.Ports;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.WhatsAppGateway.Infrastructure;

/// <summary>
/// Meta WhatsApp Cloud API implementation of IWhatsAppProvider.
/// TPL-1: message_templates list, template_analytics (batch ≤10, cursor follow, 80008 retry),
/// enable insights. Graph version from config WhatsAppGateway:GraphApiVersion (default v21.0).
/// </summary>
public sealed class MetaWhatsAppBusinessProvider(
    IHttpClientFactory httpClientFactory,
    WhatsAppTenantConfigResolver configResolver,
    Microsoft.Extensions.Configuration.IConfiguration configuration,
    ILogger<MetaWhatsAppBusinessProvider> logger) : IWhatsAppProvider
{
    private const string HttpClientName = "MetaWhatsAppCloudApi";
    private const int MaxTemplateIdsPerAnalyticsCall = 10;
    private const int MaxConcurrentAnalyticsBatches = 2;
    private const int MaxRateLimitRetries = 4;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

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

        using var response = await SendWithRateLimitRetryAsync(
            () => http.PostAsJsonAsync(requestUri, payload, ct), ct);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            logger.LogWarning(
                "WhatsApp send failed for tenant {TenantSlug}, BU {BusinessUnitId}: {StatusCode} {Body}",
                tenantSlug, businessUnitId, response.StatusCode, errorBody);

            throw new WhatsAppGatewayException(
                $"Meta WhatsApp Cloud API rejected the send for tenant '{tenantSlug}' " +
                $"(business unit '{businessUnitId}'): {ExtractMetaErrorMessage(errorBody)}");

        }

        return await ParseMessageIdResponseAsync(response, tenantSlug, ct);
    }

    public async Task<string> SendTemplateMessageAsync(
        string tenantSlug, Guid businessUnitId, string toPhoneE164, string templateName, string languageCode,
        IReadOnlyList<string> bodyParameters, string? headerImageLink = null, CancellationToken ct = default)
    {
        var config = await configResolver.ResolveAsync(tenantSlug, businessUnitId, ct);
        var apiVersion = GraphApiVersion();
        var http = CreateAuthorizedClient(config.AccessToken);

        var requestUri = $"https://graph.facebook.com/{apiVersion}/{config.PhoneNumberId}/messages";

        var componentList = new List<MetaTemplateComponent>();

        if (!string.IsNullOrWhiteSpace(headerImageLink))
        {
            componentList.Add(new MetaTemplateComponent(
                "header",
                [new MetaTemplateParameter("image", Text: null, Image: new MetaMediaLink(headerImageLink))]));
        }

        if (bodyParameters.Count > 0)
        {
            componentList.Add(new MetaTemplateComponent(
                "body",
                bodyParameters.Select(p => new MetaTemplateParameter("text", p)).ToArray()));
        }

        MetaTemplateComponent[]? components = componentList.Count > 0
            ? componentList.ToArray()
            : null;

        var payload = new MetaSendTemplateRequest(
            MessagingProduct: "whatsapp",
            To: toPhoneE164,
            Type: "template",
            Template: new MetaTemplateRef(templateName, new MetaTemplateLanguage(languageCode), components));

        using var response = await SendWithRateLimitRetryAsync(
            () => http.PostAsJsonAsync(requestUri, payload, ct), ct);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            logger.LogWarning(
                "WhatsApp template send failed for tenant {TenantSlug}, BU {BusinessUnitId}, " +
                "template '{TemplateName}' ({LanguageCode}): {StatusCode} {Body}",
                tenantSlug, businessUnitId, templateName, languageCode, response.StatusCode, errorBody);
            throw new WhatsAppGatewayException(
                $"Meta WhatsApp Cloud API rejected the template send ('{templateName}', '{languageCode}') " +
                $"for tenant '{tenantSlug}' (business unit '{businessUnitId}'): {ExtractMetaErrorMessage(errorBody)}");
        }

        return await ParseMessageIdResponseAsync(response, tenantSlug, ct);
    }

    public Task<WhatsAppDeliveryStatus> GetDeliveryStatusAsync(
        string tenantSlug, string providerMessageId, CancellationToken ct = default)
    {
        throw new NotSupportedException(
            "Meta's WhatsApp Cloud API does not support polling delivery status by message ID. " +
            "Delivery/read status is only available via webhook callbacks.");
    }

    public async Task<WhatsAppTemplateListPage> ListMessageTemplatesAsync(
        string tenantSlug,
        Guid businessUnitId,
        WhatsAppTemplateListFilter? filter = null,
        string? afterCursor = null,
        CancellationToken ct = default)
    {
        var config = await configResolver.ResolveWithWabaAsync(tenantSlug, businessUnitId, ct);
        var apiVersion = GraphApiVersion();
        var http = CreateAuthorizedClient(config.AccessToken);

        filter ??= new WhatsAppTemplateListFilter();
        var qs = new StringBuilder();
        qs.Append($"limit={Math.Clamp(filter.Limit, 1, 100)}");
        if (!string.IsNullOrWhiteSpace(filter.Name))
            qs.Append($"&name={Uri.EscapeDataString(filter.Name)}");
        if (!string.IsNullOrWhiteSpace(filter.NameOrContent))
            qs.Append($"&name_or_content={Uri.EscapeDataString(filter.NameOrContent)}");
        if (!string.IsNullOrWhiteSpace(filter.Status))
            qs.Append($"&status={Uri.EscapeDataString(filter.Status)}");
        if (!string.IsNullOrWhiteSpace(afterCursor))
            qs.Append($"&after={Uri.EscapeDataString(afterCursor)}");

        // fields kept explicit so we don't depend on Meta defaults changing
        qs.Append("&fields=id,name,status,category,language,quality_score");

        var requestUri =
            $"https://graph.facebook.com/{apiVersion}/{config.WabaId}/message_templates?{qs}";

        using var response = await SendWithRateLimitRetryAsync(
            () => http.GetAsync(requestUri, ct), ct);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            logger.LogWarning(
                "List message_templates failed for tenant {TenantSlug}, BU {BusinessUnitId}: {StatusCode} {Body}",
                tenantSlug, businessUnitId, response.StatusCode, errorBody);
            throw new WhatsAppGatewayException(
                $"Meta rejected message_templates list for tenant '{tenantSlug}' " +
                $"(business unit '{businessUnitId}'): {ExtractMetaErrorMessage(errorBody)}");
        }

        var page = await response.Content.ReadFromJsonAsync<MetaTemplateListResponse>(JsonOptions, ct)
            ?? throw new WhatsAppGatewayException("Unparseable message_templates response.");

        var templates = (page.Data ?? [])
            .Select(t => new WhatsAppMessageTemplate(
                t.Id ?? string.Empty,
                t.Name ?? string.Empty,
                t.Status ?? string.Empty,
                t.Category ?? string.Empty,
                t.Language ?? string.Empty,
                t.QualityScore?.Score))
            .ToList();

        return new WhatsAppTemplateListPage(
            templates,
            page.Paging?.Cursors?.After,
            page.Paging?.Cursors?.Before);
    }

    public async Task<WhatsAppTemplateAnalyticsResult> GetTemplateAnalyticsAsync(
        string tenantSlug,
        Guid businessUnitId,
        DateTimeOffset start,
        DateTimeOffset end,
        IReadOnlyList<string> templateIds,
        IReadOnlyList<string>? metricTypes = null,
        CancellationToken ct = default)
    {
        if (templateIds is null || templateIds.Count == 0)
            return new WhatsAppTemplateAnalyticsResult([]);

        var config = await configResolver.ResolveWithWabaAsync(tenantSlug, businessUnitId, ct);
        var apiVersion = GraphApiVersion();
        var metrics = metricTypes is { Count: > 0 }
            ? metricTypes
            : (IReadOnlyList<string>)["sent", "delivered", "read", "clicked"];

        var distinctIds = templateIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
        var batches = distinctIds
            .Chunk(MaxTemplateIdsPerAnalyticsCall)
            .Select(c => (IReadOnlyList<string>)c.ToList())
            .ToList();

        var allPoints = new List<WhatsAppTemplateAnalyticsPoint>();
        using var gate = new SemaphoreSlim(MaxConcurrentAnalyticsBatches);

        var tasks = batches.Select(async batch =>
        {
            await gate.WaitAsync(ct);
            try
            {
                return await FetchAnalyticsBatchAsync(
                    config, apiVersion, start, end, batch, metrics, tenantSlug, businessUnitId, ct);
            }
            finally
            {
                gate.Release();
            }
        });

        var batchResults = await Task.WhenAll(tasks);
        foreach (var points in batchResults)
            allPoints.AddRange(points);

        return new WhatsAppTemplateAnalyticsResult(allPoints);
    }

    public async Task EnableTemplateInsightsAsync(
        string tenantSlug, Guid businessUnitId, CancellationToken ct = default)
    {
        var config = await configResolver.ResolveWithWabaAsync(tenantSlug, businessUnitId, ct);
        var apiVersion = GraphApiVersion();
        var http = CreateAuthorizedClient(config.AccessToken);

        // Meta: POST /{WABA_ID}?is_enabled_for_insights=true — irreversible
        var requestUri =
            $"https://graph.facebook.com/{apiVersion}/{config.WabaId}?is_enabled_for_insights=true";

        using var response = await SendWithRateLimitRetryAsync(
            () => http.PostAsync(requestUri, content: null, ct), ct);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            logger.LogWarning(
                "Enable insights failed for tenant {TenantSlug}, BU {BusinessUnitId}: {StatusCode} {Body}",
                tenantSlug, businessUnitId, response.StatusCode, errorBody);
            throw new WhatsAppGatewayException(
                $"Meta rejected is_enabled_for_insights for tenant '{tenantSlug}' " +
                $"(business unit '{businessUnitId}'): {ExtractMetaErrorMessage(errorBody)}");
        }
    }

    // ── Analytics batch + cursor follow ───────────────────────────────────

    private async Task<IReadOnlyList<WhatsAppTemplateAnalyticsPoint>> FetchAnalyticsBatchAsync(
        WhatsAppTenantConfig config,
        string apiVersion,
        DateTimeOffset start,
        DateTimeOffset end,
        IReadOnlyList<string> templateIds,
        IReadOnlyList<string> metricTypes,
        string tenantSlug,
        Guid businessUnitId,
        CancellationToken ct)
    {
        var http = CreateAuthorizedClient(config.AccessToken);
        var points = new List<WhatsAppTemplateAnalyticsPoint>();
        string? after = null;

        do
        {
            var idsJson = "[" + string.Join(",", templateIds.Select(id => $"\"{id}\"")) + "]";
            var metricsJoined = string.Join(",", metricTypes);

            var qs = new StringBuilder();
            qs.Append($"start={start.ToUnixTimeSeconds()}");
            qs.Append($"&end={end.ToUnixTimeSeconds()}");
            qs.Append("&granularity=DAILY");
            qs.Append($"&metric_types={Uri.EscapeDataString(metricsJoined)}");
            qs.Append($"&template_ids={Uri.EscapeDataString(idsJson)}");
            if (!string.IsNullOrWhiteSpace(after))
                qs.Append($"&after={Uri.EscapeDataString(after)}");

            // Dedicated edge — NOT fields=template_analytics.start()... (addendum §2 item 1)
            var requestUri =
                $"https://graph.facebook.com/{apiVersion}/{config.WabaId}/template_analytics?{qs}";

            using var response = await SendWithRateLimitRetryAsync(
                () => http.GetAsync(requestUri, ct), ct);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(ct);
                logger.LogWarning(
                    "template_analytics failed for tenant {TenantSlug}, BU {BusinessUnitId}: {StatusCode} {Body}",
                    tenantSlug, businessUnitId, response.StatusCode, errorBody);
                throw new WhatsAppGatewayException(
                    $"Meta rejected template_analytics for tenant '{tenantSlug}' " +
                    $"(business unit '{businessUnitId}'): {ExtractMetaErrorMessage(errorBody)}");
            }

            var payload = await response.Content.ReadFromJsonAsync<MetaTemplateAnalyticsEnvelope>(JsonOptions, ct)
                ?? throw new WhatsAppGatewayException("Unparseable template_analytics response.");

            foreach (var block in payload.Data ?? [])
            {
                foreach (var dp in block.DataPoints ?? [])
                {
                    points.Add(new WhatsAppTemplateAnalyticsPoint(
                        dp.TemplateId ?? string.Empty,
                        dp.Start,
                        dp.End,
                        dp.Sent,
                        dp.Delivered,
                        dp.Read,
                        dp.Clicked));
                }
            }

            after = payload.Paging?.Cursors?.After;
            // Stop if no after cursor or after equals previous (defensive)
        } while (!string.IsNullOrWhiteSpace(after));

        return points;
    }

    // ── Rate-limit retry on Meta error 80008 ──────────────────────────────

    private async Task<HttpResponseMessage> SendWithRateLimitRetryAsync(
        Func<Task<HttpResponseMessage>> send,
        CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            var response = await send();
            if (response.IsSuccessStatusCode)
                return response;

            var body = await response.Content.ReadAsStringAsync(ct);
            if (!IsRateLimitError80008(body) || attempt >= MaxRateLimitRetries)
            {
                // Return non-success so callers can log + throw with their own message
                // Re-create content since we consumed the stream
                return new HttpResponseMessage(response.StatusCode)
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json"),
                    ReasonPhrase = response.ReasonPhrase
                };
            }

            response.Dispose();
            var delay = TimeSpan.FromMilliseconds(500 * Math.Pow(2, attempt));
            logger.LogWarning(
                "Meta WhatsApp rate limit 80008; retry {Attempt}/{Max} after {DelayMs}ms",
                attempt + 1, MaxRateLimitRetries, delay.TotalMilliseconds);
            await Task.Delay(delay, ct);
        }
    }

    private static bool IsRateLimitError80008(string body)
    {
        // Meta: error code 80008 — "too many calls to this WhatsApp Business account"
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var err)
                && err.TryGetProperty("code", out var code)
                && code.TryGetInt32(out var n))
            {
                return n == 80008;
            }
        }
        catch (JsonException)
        {
            // ignore parse failures
        }

        return body.Contains("80008", StringComparison.Ordinal);
    }

    // ── Shared helpers ───────────────────────────────────────────────────

    private string GraphApiVersion() =>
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
                $"Meta's response for tenant '{tenantSlug}' contained no message ID.");
    }

    private static string ExtractMetaErrorMessage(string errorBody)
    {
        try
        {
            using var doc = JsonDocument.Parse(errorBody);
            if (doc.RootElement.TryGetProperty("error", out var err))
            {
                var userMsg = err.TryGetProperty("error_user_msg", out var um) ? um.GetString() : null;
                var message = err.TryGetProperty("message", out var m) ? m.GetString() : null;
                var code = err.TryGetProperty("code", out var c) && c.TryGetInt32(out var codeVal) ? codeVal : (int?)null;
                var subcode = err.TryGetProperty("error_subcode", out var sc) && sc.TryGetInt32(out var subVal) ? subVal : (int?)null;

                var text = !string.IsNullOrWhiteSpace(userMsg) ? userMsg
                         : !string.IsNullOrWhiteSpace(message) ? message
                         : "Meta rejected the request with no message.";

                return code is not null
                    ? $"{text} (code {code}{(subcode is not null ? $", subcode {subcode}" : "")})"
                    : text;
            }
        }
        catch (JsonException) { /* not Meta's usual error shape — fall through */ }

        return errorBody.Length > 300 ? errorBody[..300] + "…" : errorBody;
    }

    // ── Wire DTOs ─────────────────────────────────────────────────────────

    private sealed record MetaSendMessageRequest(
        [property: JsonPropertyName("messaging_product")] string MessagingProduct,
        [property: JsonPropertyName("to")] string To,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("text")] MetaTextBody Text);

    private sealed record MetaTextBody(
        [property: JsonPropertyName("body")] string Body);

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
    [property: JsonPropertyName("text")] string? Text = null,
    [property: JsonPropertyName("image")] MetaMediaLink? Image = null);

    private sealed record MetaMediaLink(
        [property: JsonPropertyName("link")] string Link);

    private sealed record MetaSendMessageResponse(
        [property: JsonPropertyName("messages")] IReadOnlyList<MetaMessageIdEntry> Messages);

    private sealed record MetaMessageIdEntry(
        [property: JsonPropertyName("id")] string Id);

    private sealed class MetaTemplateListResponse
    {
        [JsonPropertyName("data")]
        public List<MetaTemplateItem>? Data { get; set; }

        [JsonPropertyName("paging")]
        public MetaPaging? Paging { get; set; }
    }

    private sealed class MetaTemplateItem
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("category")]
        public string? Category { get; set; }

        [JsonPropertyName("language")]
        public string? Language { get; set; }

        [JsonPropertyName("quality_score")]
        public MetaQualityScore? QualityScore { get; set; }
    }

    private sealed class MetaQualityScore
    {
        [JsonPropertyName("score")]
        public string? Score { get; set; }
    }

    private sealed class MetaPaging
    {
        [JsonPropertyName("cursors")]
        public MetaCursors? Cursors { get; set; }
    }

    private sealed class MetaCursors
    {
        [JsonPropertyName("before")]
        public string? Before { get; set; }

        [JsonPropertyName("after")]
        public string? After { get; set; }
    }

    private sealed class MetaTemplateAnalyticsEnvelope
    {
        [JsonPropertyName("data")]
        public List<MetaAnalyticsBlock>? Data { get; set; }

        [JsonPropertyName("paging")]
        public MetaPaging? Paging { get; set; }
    }

    private sealed class MetaAnalyticsBlock
    {
        [JsonPropertyName("data_points")]
        public List<MetaAnalyticsPoint>? DataPoints { get; set; }
    }

    private sealed class MetaAnalyticsPoint
    {
        [JsonPropertyName("template_id")]
        public string? TemplateId { get; set; }

        [JsonPropertyName("start")]
        public long Start { get; set; }

        [JsonPropertyName("end")]
        public long End { get; set; }

        [JsonPropertyName("sent")]
        public long? Sent { get; set; }

        [JsonPropertyName("delivered")]
        public long? Delivered { get; set; }

        [JsonPropertyName("read")]
        public long? Read { get; set; }

        [JsonPropertyName("clicked")]
        public long? Clicked { get; set; }
    }
}