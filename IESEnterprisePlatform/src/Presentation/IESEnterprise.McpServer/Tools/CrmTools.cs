using IESEnterprise.McpServer;
using IESEnterprise.McpServer.Services;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace IESEnterprise.McpServer.Tools;

[McpServerToolType]
public static class CrmTools
{
    [McpServerTool, Description(
        "Lists CRM leads for a tenant/business unit, optionally filtered by status. " +
        "tenantSlug must match the tenant's real subdomain slug (e.g. 'demo') — this " +
        "is REQUIRED for tenant resolution to succeed, not optional.")]
    public static async Task<IReadOnlyList<LeadSummaryDto>> CrmListLeads(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, string? statusFilter = null,
        CancellationToken ct = default)
    {
        var result = await api.ListLeadsAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, statusFilter, ct);
        return result ?? [];
    }

    [McpServerTool, Description(
        "Gets a single lead with its linked Account and Contact flattened in, if any.")]
    public static async Task<LeadDetailDto?> CrmGetLeadDetail(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid leadId, CancellationToken ct = default) =>
        await api.GetLeadDetailAsync(context.RequireBearerToken(), tenantSlug, tenantId, leadId, ct);

    [McpServerTool, Description("Lists CRM accounts for a tenant/business unit.")]
    public static async Task<IReadOnlyList<AccountResponse>> CrmListAccounts(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var result = await api.ListAccountsAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, ct);
        return result ?? [];
    }

    [McpServerTool, Description(
        "Lists CRM contacts for a tenant/business unit (ContactId, FullName, Email, Phone, AccountName). " +
        "ALWAYS pass emailFilter when the user names an email — returns only matching rows so the list is not truncated. " +
        "Match Email case-insensitively. Use the ContactId from the match when calling crm_create_lead — never invent GUIDs.")]
    public static async Task<IReadOnlyList<ContactPickerDto>> CrmListContacts(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId,
        string? emailFilter = null,
        CancellationToken ct = default)
    {
        var result = await api.ListContactsForPickerAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, ct) ?? [];

        if (string.IsNullOrWhiteSpace(emailFilter))
            return result;

        var needle = emailFilter.Trim();
        return result
            .Where(c => !string.IsNullOrWhiteSpace(c.Email)
                        && string.Equals(c.Email.Trim(), needle, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    [McpServerTool, Description(
        "Creates a new CRM lead. Set firstName/lastName/email etc. for a brand-new " +
        "person, OR set contactId to link an existing Contact instead (the server " +
        "resolves accountId from that Contact automatically — do not also pass " +
        "accountId when contactId is set).")]
    public static async Task<Guid> CrmCreateLead(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, string description, string source,
        Guid? accountId = null, Guid? contactId = null,
        string? firstName = null, string? lastName = null, string? email = null, string? phone = null,
        string? company = null, string? jobTitle = null, string? country = null, string? city = null,
        string priority = "Medium", decimal? estimatedBudget = null,
        CancellationToken ct = default)
    {
        var request = new CreateLeadRequest(
            tenantId, businessUnitId, description, source, accountId, contactId,
            firstName, lastName, email, phone, company, jobTitle, country, city,
            priority, estimatedBudget);
        return await api.CreateLeadAsync(context.RequireBearerToken(), tenantSlug, request, ct);
    }

    [McpServerTool, Description(
        "Converts a qualified lead into an Opportunity. Prefer calling crm_find_duplicate_candidates first. " +
        "If createContact is true, a Contact may be auto-created from the lead's fields.")]
    public static async Task<Guid> CrmConvertLead(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid leadId, string opportunityTitle,
        Guid? accountId = null, string? currency = null,
        decimal? estimatedValue = null, DateTimeOffset? expectedCloseDate = null,
        bool createAccount = false, string? newAccountName = null, string? newAccountType = "Prospect",
        bool createContact = false, string? contactFirstName = null, string? contactLastName = null,
        string? contactEmail = null, string? contactPhone = null,
        CancellationToken ct = default)
    {
        var request = new ConvertLeadRequest(
            tenantId, businessUnitId, opportunityTitle, accountId, currency,
            estimatedValue, expectedCloseDate, createAccount, newAccountName, newAccountType,
            createContact, contactFirstName, contactLastName, contactEmail, contactPhone);
        return await api.ConvertLeadAsync(context.RequireBearerToken(), tenantSlug, leadId, request, ct);
    }

    [McpServerTool, Description(
        "Sets a lead's Readiness Score (0-100) and Purchase Likelihood " +
        "(Low/Medium/High). If accountId is supplied and the lead has no Account " +
        "linked yet, this also links it.")]
    public static async Task CrmSetLeadQualification(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid leadId,
        int? readinessScore = null, string? purchaseLikelihood = null, Guid? accountId = null,
        CancellationToken ct = default)
    {
        var request = new SetLeadQualificationDetailsRequest(
            businessUnitId, readinessScore, purchaseLikelihood, accountId);
        await api.SetLeadQualificationDetailsAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, leadId, request, ct);
    }

    [McpServerTool, Description(
        "Advances an Opportunity to a new stage. Some stage transitions require a " +
        "document already uploaded and tagged to the current stage. Use " +
        "crm_upload_opportunity_attachment first if that happens, then retry.")]
    public static async Task CrmAdvanceOpportunityStage(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid opportunityId, string newStage,
        Guid? changedByUserId = null, string? changedByUserName = null, CancellationToken ct = default)
    {
        var request = new AdvanceStageRequest(
            tenantId, businessUnitId, newStage, changedByUserId, changedByUserName);
        await api.AdvanceOpportunityStageAsync(
            context.RequireBearerToken(), tenantSlug, opportunityId, request, ct);
    }

    [McpServerTool, Description(
        "Lists documents attached to an Opportunity's stages (metadata only).")]
    public static async Task<IReadOnlyList<AttachmentSummaryDto>> CrmListOpportunityAttachments(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid opportunityId, string? stage = null,
        CancellationToken ct = default)
    {
        var result = await api.ListOpportunityAttachmentsAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, opportunityId, stage, ct);
        return result ?? [];
    }

    [McpServerTool, Description(
        "Downloads a specific opportunity attachment by its AttachmentId.")]
    public static async Task<AttachmentFileResult> CrmDownloadOpportunityAttachment(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid attachmentId, CancellationToken ct = default) =>
        await api.DownloadOpportunityAttachmentAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, attachmentId, ct);

    /// <summary>P5-04 — attach by fileReferenceId (no base64 through the model).</summary>
    [McpServerTool, Description(
        "Attaches a previously staged file to an Opportunity, tagged to a pipeline stage. " +
        "Stage the file first via POST /api/ai/staged-files and pass fileReferenceId — " +
        "do NOT pass file bytes or base64. `stage` must match the Opportunity's CURRENT stage. " +
        "uploadedByUserId is optional; server uses the authenticated user when omitted.")]
    public static async Task<Guid> CrmUploadOpportunityAttachment(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid opportunityId, string stage,
        Guid fileReferenceId, string? fileName = null, Guid uploadedByUserId = default,
        string? description = null, CancellationToken ct = default)

    {
        return await api.UploadOpportunityAttachmentByRefAsync(
            context.RequireBearerToken(), tenantSlug, opportunityId, tenantId, businessUnitId,
            fileReferenceId, stage, fileName, uploadedByUserId, description, ct);
    }

    [McpServerTool(Name = "crm_upload_opportunity_attachment"), Description(
        "Attaches a staged file (attachmentUploadId from POST /api/crm/attachment-uploads) to an Opportunity stage.")]
    public static async Task<Guid> CrmUploadOpportunityAttachmentByStagingId(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId,
        Guid opportunityId, string stage, Guid attachmentUploadId, Guid uploadedByUserId,
        string? description = null, CancellationToken ct = default) =>
        await api.AttachStagedOpportunityAttachmentAsync(
            context.RequireBearerToken(), tenantSlug, opportunityId, tenantId, businessUnitId,
            stage, attachmentUploadId, uploadedByUserId, description, ct);

    [McpServerTool(Name = "crm_find_duplicate_candidates"), Description(
        "Finds possible duplicate leads in the BU by email, phone, company, or name.")]
    public static async Task<IReadOnlyList<DuplicateLeadCandidateDto>> CrmFindDuplicateCandidates(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId,
        Guid? leadId = null, string? email = null, string? phone = null,
        string? company = null, string? firstName = null, string? lastName = null,
        CancellationToken ct = default)
    {
        var result = await api.FindDuplicateLeadCandidatesAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId,
            leadId, email, phone, company, firstName, lastName, ct);
        return result ?? [];
    }

}
