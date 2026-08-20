// Injects a per-recipient open-tracking pixel into an email's HTML body.
// Called once per recipient inside CampaignSendWorker's send loop, using
// that recipient's own CampaignSendAttempt.Id — never the shared template
// HtmlBody directly, since the pixel must be unique per attempt to attribute
// opens to the right person.

namespace IESEnterprise.CampaignManagement.Infrastructure.Services;

internal static class EmailTrackingHtml
{
    /// <param name="html">The resolved template HTML for this send.</param>
    /// <param name="trackingBaseUrl">
    /// e.g. "https://api.yourdomain.com" — from Tracking:BaseUrl config.
    /// No trailing slash expected; one is added below.
    /// </param>
    /// <param name="tenantSlug">
    /// Embedded in the pixel URL so the tracking endpoint can resolve the
    /// correct tenant connection without requiring an ambient ITenantContext
    /// (the request is anonymous/unauthenticated — see EmailTrackingEndpoints.cs).
    /// </param>
    public static string InjectOpenTrackingPixel(string html, string trackingBaseUrl, string tenantSlug, Guid attemptId)
    {
        var pixelUrl = $"{trackingBaseUrl.TrimEnd('/')}/track/open/{Uri.EscapeDataString(tenantSlug)}/{attemptId}";
        var pixelTag = $"<img src=\"{pixelUrl}\" width=\"1\" height=\"1\" style=\"display:none;border:0;\" alt=\"\" />";

        var bodyCloseIndex = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        return bodyCloseIndex >= 0
            ? html.Insert(bodyCloseIndex, pixelTag)
            : html + pixelTag; // no </body> in the template — just append.
    }
}