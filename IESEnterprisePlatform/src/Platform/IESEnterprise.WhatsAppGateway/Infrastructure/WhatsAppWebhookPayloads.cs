// IESEnterprise.WhatsAppGateway/Infrastructure/WhatsAppWebhookPayloads.cs
using System.Text.Json.Serialization;

namespace IESEnterprise.WhatsAppGateway.Infrastructure;

public sealed record WhatsAppWebhookEnvelope(
    [property: JsonPropertyName("object")] string Object,
    [property: JsonPropertyName("entry")] List<WhatsAppWebhookEntry> Entry);

public sealed record WhatsAppWebhookEntry(
    [property: JsonPropertyName("id")] string WabaId,
    [property: JsonPropertyName("changes")] List<WhatsAppWebhookChange> Changes);

public sealed record WhatsAppWebhookChange(
    [property: JsonPropertyName("value")] WhatsAppWebhookValue Value,
    [property: JsonPropertyName("field")] string Field);

public sealed record WhatsAppWebhookValue(
    [property: JsonPropertyName("metadata")] WhatsAppWebhookMetadata Metadata,
    [property: JsonPropertyName("messages")] List<WhatsAppInboundMessage>? Messages,
    [property: JsonPropertyName("statuses")] List<WhatsAppMessageStatus>? Statuses);

public sealed record WhatsAppWebhookMetadata(
    [property: JsonPropertyName("phone_number_id")] string PhoneNumberId);

public sealed record WhatsAppInboundMessage(
    [property: JsonPropertyName("from")] string From,
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("timestamp")] string Timestamp,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("text")] WhatsAppTextBody? Text);
// Other message types (image/document/interactive/button) intentionally
// NOT modeled yet — v1 handles "type":"text" only, everything else is
// logged to Unmatched with a placeholder body. Real scope decision,
// not an oversight: confirm which non-text types matter before adding.

public sealed record WhatsAppTextBody([property: JsonPropertyName("body")] string Body);

public sealed record WhatsAppMessageStatus(
    [property: JsonPropertyName("id")] string MessageId,
    [property: JsonPropertyName("status")] string Status, // sent|delivered|read|failed
    [property: JsonPropertyName("timestamp")] string Timestamp);