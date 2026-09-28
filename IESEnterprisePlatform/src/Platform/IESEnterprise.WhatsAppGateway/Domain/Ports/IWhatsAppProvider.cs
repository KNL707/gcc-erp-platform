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
    /// <paramref name="headerImageLink"/> is required when the Meta template header is IMAGE
    /// (public HTTPS URL). Omit for text-only / no-header templates.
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

    Task<WhatsAppTemplateListPage> ListMessageTemplatesAsync(
        string tenantSlug,
        Guid businessUnitId,
        WhatsAppTemplateListFilter? filter = null,
        string? afterCursor = null,
        CancellationToken ct = default);

    Task<WhatsAppTemplateAnalyticsResult> GetTemplateAnalyticsAsync(
        string tenantSlug,
        Guid businessUnitId,
        DateTimeOffset start,
        DateTimeOffset end,
        IReadOnlyList<string> templateIds,
        IReadOnlyList<string>? metricTypes = null,
        CancellationToken ct = default);

    Task EnableTemplateInsightsAsync(
        string tenantSlug,
        Guid businessUnitId,
        CancellationToken ct = default);
}
