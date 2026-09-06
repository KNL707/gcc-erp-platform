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
/// </summary>
public interface IWhatsAppProvider
{
    /// <summary>
    /// Sends a free-form text message to a WhatsApp number for the given
    /// tenant. Returns the provider's own message ID (Meta's "wamid.xxx"
    /// identifier) so it can later be correlated with delivery-status
    /// webhook callbacks (WA-3) and stored on the resulting
    /// Activity(Type=WhatsAppMessage) record.
    /// </summary>
    /// <param name="tenantSlug">
    /// Used to resolve this tenant's own WhatsApp Business phone-number-ID
    /// and access token via IKeyVaultService — see
    /// WhatsAppTenantConfigResolver. Every tenant has its own WhatsApp
    /// Business number; there is no shared/platform-wide sender identity.
    /// </param>
    /// <param name="toPhoneE164">
    /// Recipient number in E.164 format (e.g. "+971501234567"). The caller
    /// is responsible for normalization — this provider does not attempt
    /// to reformat or validate phone number shape beyond what Meta's own
    /// API rejects.
    /// </param>
    Task<string> SendMessageAsync(
        string tenantSlug,
        string toPhoneE164,
        string body,
        CancellationToken ct = default);

    /// <summary>
    /// NOT SUPPORTED by the Meta implementation — see
    /// MetaWhatsAppBusinessProvider's implementation comment for why.
    /// Meta's WhatsApp Cloud API has no synchronous "get status by message
    /// ID" REST endpoint; delivery/read status arrives ONLY via webhook
    /// callbacks (WA-3's webhook receiver), which must persist status
    /// against the provider message ID as it arrives. This method exists
    /// on the interface purely for provider-abstraction symmetry, in case
    /// a future BSP genuinely supports polling. Callers needing delivery
    /// status today must read whatever WA-3 persists from the webhook,
    /// not call this method.
    /// </summary>
    Task<WhatsAppDeliveryStatus> GetDeliveryStatusAsync(
        string tenantSlug,
        string providerMessageId,
        CancellationToken ct = default);
}