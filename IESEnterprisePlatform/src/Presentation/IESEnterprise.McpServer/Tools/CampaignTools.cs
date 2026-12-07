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

    [McpServerTool, Description("Archives an email template so it no longer appears as selectable for new campaigns.")]
    public static async Task CampaignArchiveEmailTemplate(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid templateId,
        CancellationToken ct = default)
    {
        var request = new EmailTemplateActionRequest(tenantId, businessUnitId);
        await api.ArchiveEmailTemplateAsync(context.RequireBearerToken(), tenantSlug, templateId, request, ct);
    }

    [McpServerTool, Description("Restores a previously archived email template.")]
    public static async Task CampaignUnarchiveEmailTemplate(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid templateId,
        CancellationToken ct = default)
    {
        var request = new EmailTemplateActionRequest(tenantId, businessUnitId);
        await api.UnarchiveEmailTemplateAsync(context.RequireBearerToken(), tenantSlug, templateId, request, ct);
    }

    [McpServerTool, Description("Lists campaign segments (audience lists) for a tenant/business unit.")]
    public static async Task<IReadOnlyList<CampaignSegmentDto>> CampaignListSegments(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var result = await api.ListSegmentsAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, ct);
        return result ?? [];
    }

    [McpServerTool, Description("Lists single-send email campaigns (including A/B tests) for a tenant/business unit.")]
    public static async Task<IReadOnlyList<SingleSendCampaignDto>> CampaignListSingleSendCampaigns(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var result = await api.ListSingleSendCampaignsAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, ct);
        return result ?? [];
    }

    [McpServerTool, Description("Gets full detail for a single single-send campaign, including its target segment and status.")]
    public static Task<SingleSendCampaignDetailDto?> CampaignGetSingleSendCampaign(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid campaignId, CancellationToken ct = default) =>
        api.GetSingleSendCampaignAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, campaignId, ct);

    [McpServerTool, Description(
        "Gets send-progress status for a single-send campaign — recipients sent/opened/failed.")]
    public static Task<CampaignSendStatusDto?> CampaignGetSendStatus(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid campaignId, CancellationToken ct = default) =>
        api.GetSendStatusAsync(context.RequireBearerToken(), tenantSlug, tenantId, campaignId, ct);

    [McpServerTool, Description("Lists workflow (multi-step, automated) campaigns for a tenant/business unit.")]
    public static async Task<IReadOnlyList<WorkflowCampaignDto>> CampaignListWorkflowCampaigns(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var result = await api.ListWorkflowCampaignsAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, ct);
        return result ?? [];
    }

    [McpServerTool, Description("Gets full detail for a single workflow campaign, including its steps and transitions.")]
    public static Task<WorkflowCampaignDetailDto?> CampaignGetWorkflowCampaign(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid campaignId, CancellationToken ct = default) =>
        api.GetWorkflowCampaignAsync(context.RequireBearerToken(), tenantSlug, tenantId, campaignId, ct);

    /// <summary>
    /// P6 Campaign agent — draft a segment only (no members, no send).
    /// sourceType: 1 = DynamicCrm, 2 = StaticList (default).
    /// </summary>
    [McpServerTool(Name = "campaign_create_segment"), Description(
        "Creates a DRAFT campaign audience segment (name + description). Does NOT add members and does NOT send email. " +
        "sourceType: 1=DynamicCrm, 2=StaticList (prefer 2 for agent-drafted lists). " +
        "externalReferenceId is optional for StaticList (pass empty string if unknown).")]
    public static async Task<Guid> CampaignCreateSegment(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId,
        string name, string description,
        int sourceType = 2, string? externalReferenceId = null,
        CancellationToken ct = default)
    {
        var request = new CreateCampaignSegmentRequest(
            tenantId, businessUnitId, name, description ?? "",
            sourceType <= 0 ? 2 : sourceType,
            externalReferenceId ?? "");
        return await api.CreateSegmentAsync(context.RequireBearerToken(), tenantSlug, request, ct);
    }
}
