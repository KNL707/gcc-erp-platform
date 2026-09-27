namespace IESEnterprise.WhatsAppGateway.Domain.Ports;

/// <summary>
/// Delivery status of a previously-sent WhatsApp message.
/// </summary>
public enum WhatsAppDeliveryStatus
{
    Sent = 1,
    Delivered = 2,
    Read = 3,
    Failed = 4,
    Unknown = 5
}

/// <summary>
/// Provider abstraction for sending WhatsApp Business messages. Mirrors the
/// architectural PATTERN of ILlmProvider from the Mobile Extension plan
/// (interface + swappable concrete implementation per BSP) — but note that
/// plan's own code was never confirmed to exist (v16 §0.3), so this session
/// treats it as a design precedent to follow, not real code being reused.
///
/// BSP LOCKED for v1: Meta WhatsApp Cloud API (Productivity Gap Closure Plan,
/// Track 5, WA-1 — confirmed, not Twilio). If a second BSP is ever added, it
/// implements this same interface. Do not widen this interface to
/// accommodate one provider's quirks — quirks belong in the implementation.
///
/// MULTI-NUMBER-PER-TENANT CHANGE (this session): a tenant can now have
/// more than one configured WhatsApp Business number, each linked to a
/// specific BusinessUnit. Every send now requires the caller's
/// businessUnitId so the gateway knows WHICH of the tenant's numbers to
/// send from. This is not a new concept to callers — every existing
/// call site (SendWhatsAppMessageCommand, etc., per ApiClient.cs's
/// SendWhatsAppMessageRequest) already carries a BusinessUnitId for
/// Activity attribution; this change just also uses it for credential
/// resolution. See WhatsAppTenantConfigResolver for the fallback
/// behavior when a BU has no dedicated number configured.
/// </summary>
public interface IWhatsAppProvider
{
    /// <summary>
    /// Sends a free-form text message to a WhatsApp number for the given
    /// tenant and business unit. Returns the provider's own message ID
    /// (Meta's "wamid.xxx" identifier) so it can later be correlated with
    /// delivery-status webhook callbacks (WA-3) and stored on the resulting
    /// Activity(Type=WhatsAppMessage) record.
    ///
    /// ONLY appropriate for a 1:1, business-initiated reply within Meta's
    /// 24-hour customer-service window (i.e. a rep responding to a customer
    /// who messaged recently) — NEVER for bulk/campaign sends. See
    /// SendTemplateMessageAsync for that case. This method does not itself
    /// verify the 24-hour window — that check belongs in the caller
    /// (SendWhatsAppMessageCommand's handler), and is a known open item as
    /// of this writing, not yet implemented there either.
    ///
    /// businessUnitId selects WHICH of the tenant's configured numbers this
    /// send goes out from. If the given BU has no dedicated number
    /// configured, the gateway falls back to the tenant's legacy/default
    /// number (see WhatsAppTenantConfigResolver) — it does NOT throw purely
    /// because a BU-specific number is missing, only when neither a
    /// BU-specific NOR a tenant default number exists.
    /// </summary>
    Task<string> SendMessageAsync(
        string tenantSlug,
        Guid businessUnitId,
        string toPhoneE164,
        string body,
        CancellationToken ct = default);

    /// <summary>
    /// Sends a pre-approved WhatsApp message TEMPLATE — the ONLY mechanism
    /// Meta allows for business-initiated bulk/campaign sends, or any
    /// business-initiated message sent outside the 24-hour customer-service
    /// window. templateName must exactly match an already-approved template
    /// in the tenant's WhatsApp Business Manager account; languageCode is
    /// Meta's required language tag (e.g. "en_US"); bodyParameters are
    /// substituted, in order, into the template's numbered placeholders
    /// ({{1}}, {{2}}, ...) — pass an empty list for a template with no
    /// variables. This platform does not validate templateName against
    /// Meta's actual approved-template list in v1 (no sync mechanism
    /// exists) — a mismatch surfaces as a WhatsAppGatewayException from
    /// Meta's own rejection, not a pre-flight check here.
    ///
    /// businessUnitId — same resolution/fallback behavior as
    /// SendMessageAsync above. NOTE: templates are approved per WhatsApp
    /// Business Account, and each configured number may sit on a
    /// different WABA — a template approved for one BU's number is not
    /// guaranteed to exist/be approved on another BU's number. This
    /// platform does not cross-check that in v1; a mismatch surfaces as a
    /// Meta rejection, same as the templateName caveat above.
    /// </summary>
    Task<string> SendTemplateMessageAsync(
        string tenantSlug,
        Guid businessUnitId,
        string toPhoneE164,
        string templateName,
        string languageCode,
        IReadOnlyList<string> bodyParameters,
        CancellationToken ct = default);

    /// <summary>
    /// NOT SUPPORTED by the Meta implementation — see
    /// MetaWhatsAppBusinessProvider's implementation comment for why.
    /// Meta's WhatsApp Cloud API does not expose a REST endpoint to poll
    /// a message's status by ID; status only arrives via webhook
    /// (WA-3). Throwing here rather than faking a call that would 404
    /// against a nonexistent endpoint, or worse, silently return a
    /// wrong/stale status.
    /// </summary>
    Task<WhatsAppDeliveryStatus> GetDeliveryStatusAsync(
        string tenantSlug,
        string providerMessageId,
        CancellationToken ct = default);
}