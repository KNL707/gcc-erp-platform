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
/// Provider abstraction for WhatsApp Business Cloud API operations.
/// BSP locked for v1: Meta (not Twilio).
///
/// Multi-number-per-tenant: every send resolves credentials via
/// (tenantSlug, businessUnitId). Templates/analytics require a stored WABA ID.
/// </summary>
public interface IWhatsAppProvider
{
    /// <summary>
    /// Free-form text send — only for 1:1 replies inside the 24-hour window.
    /// </summary>
    Task<string> SendMessageAsync(
        string tenantSlug,
        Guid businessUnitId,
        string toPhoneE164,
        string body,
        CancellationToken ct = default);

    /// <summary>
    /// Template send — required for bulk/campaign and outside the 24-hour window.
    /// </summary>
    Task<string> SendTemplateMessageAsync(
        string tenantSlug,
        Guid businessUnitId,
        string toPhoneE164,
        string templateName,
        string languageCode,
        IReadOnlyList<string> bodyParameters,
        string? headerImageLink = null,
        CancellationToken ct = default);

    /// <summary>
    /// Not supported by Meta — status arrives only via webhook.
    /// </summary>
    Task<WhatsAppDeliveryStatus> GetDeliveryStatusAsync(
        string tenantSlug,
        string providerMessageId,
        CancellationToken ct = default);

    /// <summary>
    /// Lists message templates for the WABA resolved for this tenant/BU.
    /// Cursor-paginated; pass <paramref name="afterCursor"/> from a prior page's NextCursor.
    /// Filter name/name_or_content behavior is Meta-side and not fully documented — treat as opaque until sandbox spike.
    /// </summary>
    Task<WhatsAppTemplateListPage> ListMessageTemplatesAsync(
        string tenantSlug,
        Guid businessUnitId,
        WhatsAppTemplateListFilter? filter = null,
        string? afterCursor = null,
        CancellationToken ct = default);

    /// <summary>
    /// Template analytics via GET /{WABA_ID}/template_analytics.
    /// Internally batches templateIds into groups of ≤10, runs with capped concurrency,
    /// follows paging.cursors, and retries on Meta error 80008.
    /// Callers must not invoke this when tenant has not enabled insights (IsInsightsEnabled).
    /// </summary>
    Task<WhatsAppTemplateAnalyticsResult> GetTemplateAnalyticsAsync(
        string tenantSlug,
        Guid businessUnitId,
        DateTimeOffset start,
        DateTimeOffset end,
        IReadOnlyList<string> templateIds,
        IReadOnlyList<string>? metricTypes = null,
        CancellationToken ct = default);

    /// <summary>
    /// POST /{WABA_ID}?is_enabled_for_insights=true — irreversible on Meta's side.
    /// Only call after explicit tenant consent is captured in UI.
    /// </summary>
    Task EnableTemplateInsightsAsync(
        string tenantSlug,
        Guid businessUnitId,
        CancellationToken ct = default);
}
