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

    // Calls the picker endpoint (GET /api/crm/contacts/picker), NOT the plain
    // contact list — confirmed against CrmEndpoints.cs this is the same
    // ListContactsForPickerQuery the Existing-Contact picker UI uses, and it's
    // the only one of the two contact endpoints that includes AccountName.
    [McpServerTool, Description(
        "Lists CRM contacts for a tenant/business unit, with each contact's Account name included.")]
    public static async Task<IReadOnlyList<ContactPickerDto>> CrmListContacts(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var result = await api.ListContactsForPickerAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, businessUnitId, ct);
        return result ?? [];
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
        "Converts a qualified lead into an Opportunity. IMPORTANT: if createAccount " +
        "is true and the lead has no Account yet, a new Account is created from " +
        "newAccountName (or the lead's own Company field if not given). If " +
        "createContact is true, a new Contact is ALSO created from the lead's own " +
        "captured name/email/phone fields — including cases where the lead has no " +
        "name data at all, which produces a Contact with a placeholder name. Tell " +
        "the user this is happening if createContact is set and the lead's name " +
        "fields look empty, rather than silently creating an unlabeled Contact.")]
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

    // CONFIRMED: SetLeadQualificationDetailsRequest has no UserId field — this
    // command is unaffected by known issue #52 (that bug lives in the separate,
    // out-of-scope QualifyLeadRequest/QualifyLeadAsync pair). No audit-trail
    // gap to work around here.
    [McpServerTool, Description(
        "Sets a lead's Readiness Score (0-100) and Purchase Likelihood " +
        "(Low/Medium/High). If accountId is supplied and the lead has no Account " +
        "linked yet, this also links it — which may auto-create a Contact from the " +
        "lead's own data if it has none (same caveat as convert_lead: mention this " +
        "to the user if the lead's name fields are empty).")]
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

    // changedByUserId is now an EXPLICIT parameter, not sourced from
    // context.UserId. That client-side "sub" claim decode is confirmed
    // unreliable this session — OpenIddict access tokens here are
    // JWE-encrypted, which JwtSecurityTokenHandler cannot read at all, and
    // there is no live /connect/userinfo endpoint to resolve it server-side
    // either. Same reasoning as tenantSlug below: don't depend on a decode
    // that's proven not to work, ask the caller directly instead.
    [McpServerTool, Description(
        "Advances an Opportunity to a new stage. Some stage transitions require a " +
        "document already uploaded and tagged to the current stage (e.g. moving to " +
        "'Negotiation' requires a document tagged 'Proposal') — if that requirement " +
        "isn't met, this call fails with a specific message naming which document " +
        "tag is missing. Use crm_upload_opportunity_attachment first if that happens, " +
        "then retry. changedByUserId is optional but recommended for audit trail.")]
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
        "Lists documents attached to an Opportunity's stages (metadata only — " +
        "filename, size, uploader, upload date — never the file bytes). Optionally " +
        "filter to a single stage tag.")]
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
        "Downloads a specific opportunity attachment by its AttachmentId (from " +
        "crm_list_opportunity_attachments). Returns the raw file bytes, filename, " +
        "and content type.")]
    public static async Task<AttachmentFileResult> CrmDownloadOpportunityAttachment(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid attachmentId, CancellationToken ct = default) =>
        await api.DownloadOpportunityAttachmentAsync(
            context.RequireBearerToken(), tenantSlug, tenantId, attachmentId, ct);

    // C2 CONFIRMED CLOSED (verified directly against the real
    // UploadOpportunityStageAttachmentHandler): the current-stage guard is
    // already enforced server-side, throwing a clear CrmDomainException when
    // `stage` doesn't match the opportunity's actual current status. No
    // client-side stage-match pre-check added here — that would duplicate
    // logic the server now correctly owns.
    //
    // uploadedByUserId is now an EXPLICIT REQUIRED parameter — was
    // context.RequireUserId(), removed for the same reason as
    // changedByUserId above: the client-side "sub" decode this relied on is
    // confirmed broken for this Api's (encrypted) token format, and there is
    // no server-side resolution endpoint available to fall back on. This
    // reopens a minor integrity note flagged earlier in this session (a
    // caller COULD misattribute an upload to someone else) — the server
    // doesn't independently verify this value either. Accepted as a known,
    // documented tradeoff for now; tighten this once real, decodable auth is
    // wired through end-to-end.
    //
    // fileDataBase64: file bytes MUST arrive as a base64-encoded string —
    // MCP tool arguments are plain JSON, there is no native binary-argument
    // convention being relied on here.
    [McpServerTool, Description(
        "Uploads a PDF/DOC/DOCX document (max 10MB) and attaches it to an " +
        "Opportunity, tagged to a pipeline stage. IMPORTANT: `stage` must exactly " +
        "match the Opportunity's CURRENT stage (e.g. 'Proposal', 'Negotiation') — " +
        "the server rejects uploads tagged to any other stage. Check the " +
        "opportunity's current status first if unsure. fileDataBase64 must be the " +
        "file's raw bytes, base64-encoded. uploadedByUserId should be the real " +
        "calling user's id for audit purposes.")]
    public static async Task<Guid> CrmUploadOpportunityAttachment(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, Guid opportunityId, string stage,
        string fileName, string fileDataBase64, Guid uploadedByUserId,
        string? description = null, CancellationToken ct = default)
    {
        var fileData = Convert.FromBase64String(fileDataBase64);

        return await api.UploadOpportunityAttachmentAsync(
            context.RequireBearerToken(), tenantSlug, opportunityId, tenantId, businessUnitId,
            stage, fileName, fileData, uploadedByUserId, uploadedByUserName: null,
            description: description, ct: ct);
    }

    [McpServerTool, Description(
        "Gets a pipeline snapshot (open opportunities grouped by stage, with counts and total " +
        "estimated value) derived directly from live Opportunity data - NOT the SalesPipelineEntry " +
        "projection, which can be stale or missing for opportunities not created via lead conversion.")]
    public static Task<PipelineSnapshot> CrmGetPipelineSnapshot(
        McpToolContext context, McpApiClient api,
        string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default) =>
        CrmResources.PipelineResource(context, api, tenantSlug, tenantId, businessUnitId, ct);
}