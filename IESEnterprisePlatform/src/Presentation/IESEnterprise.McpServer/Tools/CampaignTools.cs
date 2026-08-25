using IESEnterprise.McpServer;
using IESEnterprise.McpServer.Services;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace IESEnterprise.McpServer.Tools;

[McpServerToolType]
public static class CampaignTools
{
    [McpServerTool, Description(
        "Lists email templates for a tenant/business unit, including archived ones " +
        "(check IsArchived on each result — there is no separate filter parameter).")]
    public static async Task<IReadOnlyList<EmailTemplateDto>> CampaignListEmailTemplates(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var result = await api.ListEmailTemplatesAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, ct);
        return result ?? [];
    }

    [McpServerTool, Description(
        "Gets a single email template's full content, including HtmlBody and " +
        "PlainTextFallback.")]
    public static async Task<EmailTemplateDetailDto?> CampaignGetEmailTemplate(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid templateId, CancellationToken ct = default) =>
        await api.GetEmailTemplateAsync(context.RequireBearerToken(), tenantSlug, tenantId, templateId, ct);

    // Deliberately generates NOTHING itself — this tool's caller (the MCP
    // client / LLM on the other end) is expected to have already drafted
    // subject/htmlBody and pass finished text in. There is no server-side
    // or Ollama-backed generation behind this tool — that stays isolated to
    // EmailTemplates.razor's own "Generate with AI" button in the Blazor UI
    // (OllamaCompletionService), a completely separate code path. Do not
    // wire this tool to call Ollama — that would duplicate, not reuse, it.
    [McpServerTool, Description(
        "Creates a new email template. htmlBody must be valid HTML suitable for an " +
        "email client — inline styles only (no <style> blocks, no external CSS, no " +
        "<script> tags). This tool does not generate content itself — draft the " +
        "subject and HTML body yourself before calling this.")]
    public static async Task<Guid> CampaignCreateEmailTemplate(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId,
        string name, string subject, string htmlBody, string? plainTextFallback = null,
        CancellationToken ct = default)
    {
        var request = new CreateEmailTemplateRequest(
            tenantId, businessUnitId, name, subject, htmlBody, plainTextFallback);
        return await api.CreateEmailTemplateAsync(context.RequireBearerToken(), tenantSlug, request, ct);
    }

    [McpServerTool, Description(
        "Archives an email template so it no longer appears as selectable for new campaigns.")]
    public static async Task CampaignArchiveEmailTemplate(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid templateId, CancellationToken ct = default)
    {
        var request = new EmailTemplateActionRequest(tenantId, businessUnitId);
        await api.ArchiveEmailTemplateAsync(context.RequireBearerToken(), tenantSlug, templateId, request, ct);
    }

    [McpServerTool, Description("Restores a previously archived email template.")]
    public static async Task CampaignUnarchiveEmailTemplate(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid templateId, CancellationToken ct = default)
    {
        var request = new EmailTemplateActionRequest(tenantId, businessUnitId);
        await api.UnarchiveEmailTemplateAsync(context.RequireBearerToken(), tenantSlug, templateId, request, ct);
    }
}