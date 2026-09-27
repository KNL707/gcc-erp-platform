namespace IESEnterprise.WhatsAppGateway.Domain.Ports;

/// <summary>
/// Meta message template summary as returned by GET /{WABA_ID}/message_templates.
/// Status values are Meta's strings (APPROVED, PENDING, REJECTED, etc.).
/// </summary>
public sealed record WhatsAppMessageTemplate(
    string Id,
    string Name,
    string Status,
    string Category,
    string Language,
    string? QualityScore);

/// <summary>
/// One page of message_templates (cursor-paginated by Meta).
/// </summary>
public sealed record WhatsAppTemplateListPage(
    IReadOnlyList<WhatsAppMessageTemplate> Templates,
    string? NextCursor,
    string? PreviousCursor);

/// <summary>
/// Daily (or other granularity) analytics point for a single template.
/// Read/click counts decay after 7 days per Meta limitations — callers
/// must surface that in UI when range &gt; 7 days.
/// </summary>
public sealed record WhatsAppTemplateAnalyticsPoint(
    string TemplateId,
    long StartUnix,
    long EndUnix,
    long? Sent,
    long? Delivered,
    long? Read,
    long? Clicked);

/// <summary>
/// Aggregated analytics result after internal batching (≤10 template IDs
/// per Meta call) and following analytics response cursors.
/// </summary>
public sealed record WhatsAppTemplateAnalyticsResult(
    IReadOnlyList<WhatsAppTemplateAnalyticsPoint> DataPoints);

/// <summary>
/// Optional filters for message_templates list. Meta documents name and
/// name_or_content params; whether they are exact vs substring is
/// UNVERIFIED (addendum §2 item 7) — do not assume either until sandbox spike.
/// </summary>
public sealed record WhatsAppTemplateListFilter(
    string? Name = null,
    string? NameOrContent = null,
    string? Status = null,
    int Limit = 50);
