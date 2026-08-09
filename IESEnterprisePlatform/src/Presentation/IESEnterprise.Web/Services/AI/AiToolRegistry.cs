using System.Text.Json;
using IESEnterprise.McpServer.Services;
using IESEnterprise.McpServer.Tools;
using IESEnterprise.McpServer;
using IESEnterprise.Web.Auth;

namespace IESEnterprise.Web.Services.Ai;

public sealed class AiToolRegistry(
    IHttpClientFactory factory, BearerTokenAccessor tokenAccessor,
    TenantSlugAccessor slugAccessor, ICurrentUserContext currentUser)
{
    private readonly McpApiClient _api = new(factory.CreateClient("api"));

    private readonly Dictionary<string, (string Description, bool IsWrite, string Schema,
        Func<JsonElement, CancellationToken, Task<object?>> Invoke)> _tools = new();

    public AiToolRegistry Build()
    {
        McpToolContext Ctx() => new(tokenAccessor.Token
            ?? throw new InvalidOperationException("No bearer token available for this circuit."));
        string Slug() => slugAccessor.Slug
            ?? throw new InvalidOperationException("No tenant slug available for this circuit.");

        static Guid? OptGuid(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetGuid() : null;
        static string? OptStr(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetString() : null;
        static decimal? OptDec(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetDecimal() : null;
        static int? OptInt(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetInt32() : null;
        static bool OptBool(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.GetBoolean();

        // ── CRM — read ────────────────────────────────────────────────────

        Register("crm_list_leads", "Lists CRM leads for a tenant/business unit, optionally filtered by status.",
            isWrite: false,
            Schema(("tenantId", "string", true), ("businessUnitId", "string", true), ("statusFilter", "string", false)),
            async (a, ct) => await CrmTools.CrmListLeads(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: a.GetProperty("tenantId").GetGuid(), businessUnitId: a.GetProperty("businessUnitId").GetGuid(),
                statusFilter: OptStr(a, "statusFilter"), ct: ct));

        Register("crm_get_lead_detail", "Gets a single lead with linked Account/Contact flattened in.",
            isWrite: false,
            Schema(("tenantId", "string", true), ("leadId", "string", true)),
            async (a, ct) => await CrmTools.CrmGetLeadDetail(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: a.GetProperty("tenantId").GetGuid(), leadId: a.GetProperty("leadId").GetGuid(), ct: ct));

        Register("crm_list_accounts", "Lists CRM accounts for a tenant/business unit.",
            isWrite: false,
            Schema(("tenantId", "string", true), ("businessUnitId", "string", true)),
            async (a, ct) => await CrmTools.CrmListAccounts(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: a.GetProperty("tenantId").GetGuid(), businessUnitId: a.GetProperty("businessUnitId").GetGuid(), ct: ct));

        Register("crm_list_contacts", "Lists CRM contacts for a tenant/business unit, each with its Account name.",
            isWrite: false,
            Schema(("tenantId", "string", true), ("businessUnitId", "string", true)),
            async (a, ct) => await CrmTools.CrmListContacts(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: a.GetProperty("tenantId").GetGuid(), businessUnitId: a.GetProperty("businessUnitId").GetGuid(), ct: ct));

        Register("crm_list_opportunity_attachments", "Lists documents attached to an Opportunity's stages (metadata only).",
            isWrite: false,
            Schema(("tenantId", "string", true), ("opportunityId", "string", true), ("stage", "string", false)),
            async (a, ct) => await CrmTools.CrmListOpportunityAttachments(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: a.GetProperty("tenantId").GetGuid(), opportunityId: a.GetProperty("opportunityId").GetGuid(),
                stage: OptStr(a, "stage"), ct: ct));

        // download intentionally NOT registered — binary content has no
        // sensible place in a text chat turn.

        // ── CRM — write ──────────────────────────────────────────────────

        Register("crm_create_lead",
            "Creates a new CRM lead. Set firstName/lastName/etc. for a new person, OR set contactId to link an " +
            "existing Contact (server resolves accountId automatically from that Contact — do not also pass accountId then).",
            isWrite: true,
            Schema(("tenantId", "string", true), ("businessUnitId", "string", true),
                   ("description", "string", true), ("source", "string", true),
                   ("accountId", "string", false), ("contactId", "string", false),
                   ("firstName", "string", false), ("lastName", "string", false), ("email", "string", false),
                   ("phone", "string", false), ("company", "string", false), ("jobTitle", "string", false),
                   ("country", "string", false), ("city", "string", false), ("priority", "string", false),
                   ("estimatedBudget", "number", false)),
            async (a, ct) => await CrmTools.CrmCreateLead(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: a.GetProperty("tenantId").GetGuid(), businessUnitId: a.GetProperty("businessUnitId").GetGuid(),
                description: a.GetProperty("description").GetString()!, source: a.GetProperty("source").GetString()!,
                accountId: OptGuid(a, "accountId"), contactId: OptGuid(a, "contactId"),
                firstName: OptStr(a, "firstName"), lastName: OptStr(a, "lastName"), email: OptStr(a, "email"),
                phone: OptStr(a, "phone"), company: OptStr(a, "company"), jobTitle: OptStr(a, "jobTitle"),
                country: OptStr(a, "country"), city: OptStr(a, "city"), priority: OptStr(a, "priority") ?? "Medium",
                estimatedBudget: OptDec(a, "estimatedBudget"), ct: ct));

        Register("crm_convert_lead",
            "Converts a qualified lead into an Opportunity. If createContact is true, a Contact is auto-created " +
            "from the lead's own captured fields — even with no name data, producing a placeholder-named Contact. " +
            "Tell the user this will happen before calling this tool, not after.",
            isWrite: true,
            Schema(("tenantId", "string", true), ("businessUnitId", "string", true), ("leadId", "string", true),
                   ("opportunityTitle", "string", true), ("accountId", "string", false), ("currency", "string", false),
                   ("estimatedValue", "number", false), ("expectedCloseDate", "string", false),
                   ("createAccount", "boolean", false), ("newAccountName", "string", false), ("newAccountType", "string", false),
                   ("createContact", "boolean", false), ("contactFirstName", "string", false), ("contactLastName", "string", false),
                   ("contactEmail", "string", false), ("contactPhone", "string", false)),
            async (a, ct) => await CrmTools.CrmConvertLead(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: a.GetProperty("tenantId").GetGuid(), businessUnitId: a.GetProperty("businessUnitId").GetGuid(),
                leadId: a.GetProperty("leadId").GetGuid(), opportunityTitle: a.GetProperty("opportunityTitle").GetString()!,
                accountId: OptGuid(a, "accountId"), currency: OptStr(a, "currency"), estimatedValue: OptDec(a, "estimatedValue"),
                expectedCloseDate: a.TryGetProperty("expectedCloseDate", out var ecd) && ecd.ValueKind != JsonValueKind.Null
                    ? ecd.GetDateTimeOffset() : null,
                createAccount: OptBool(a, "createAccount"), newAccountName: OptStr(a, "newAccountName"),
                newAccountType: OptStr(a, "newAccountType") ?? "Prospect",
                createContact: OptBool(a, "createContact"), contactFirstName: OptStr(a, "contactFirstName"),
                contactLastName: OptStr(a, "contactLastName"), contactEmail: OptStr(a, "contactEmail"),
                contactPhone: OptStr(a, "contactPhone"), ct: ct));

        Register("crm_set_lead_qualification",
            "Sets a lead's Readiness Score (0-100) and Purchase Likelihood (Low/Medium/High). Linking a new " +
            "accountId when the lead has no Contact yet may auto-create one from the lead's own data.",
            isWrite: true,
            Schema(("tenantId", "string", true), ("businessUnitId", "string", true), ("leadId", "string", true),
                   ("readinessScore", "integer", false), ("purchaseLikelihood", "string", false), ("accountId", "string", false)),
            async (a, ct) =>
            {
                await CrmTools.CrmSetLeadQualification(
                    context: Ctx(), api: _api, tenantSlug: Slug(),
                    tenantId: a.GetProperty("tenantId").GetGuid(), businessUnitId: a.GetProperty("businessUnitId").GetGuid(),
                    leadId: a.GetProperty("leadId").GetGuid(), readinessScore: OptInt(a, "readinessScore"),
                    purchaseLikelihood: OptStr(a, "purchaseLikelihood"), accountId: OptGuid(a, "accountId"), ct: ct);
                return null;
            });

        Register("crm_advance_opportunity_stage",
            "Advances an Opportunity to a new stage. Fails with a specific message naming a required document tag " +
            "if the stage-gate requirement isn't met — read that message and call crm_upload_opportunity_attachment first.",
            isWrite: true,
            Schema(("tenantId", "string", true), ("businessUnitId", "string", true), ("opportunityId", "string", true),
                   ("newStage", "string", true)),
            async (a, ct) =>
            {
                // changedByUserId comes from the real logged-in Web user, not
                // the model — same reasoning CrmTools itself now documents
                // for why this can't come from a JWT decode.
                await CrmTools.CrmAdvanceOpportunityStage(
                    context: Ctx(), api: _api, tenantSlug: Slug(),
                    tenantId: a.GetProperty("tenantId").GetGuid(), businessUnitId: a.GetProperty("businessUnitId").GetGuid(),
                    opportunityId: a.GetProperty("opportunityId").GetGuid(), newStage: a.GetProperty("newStage").GetString()!,
                    changedByUserId: currentUser.UserId, changedByUserName: currentUser.DisplayName, ct: ct);
                return null;
            });

        Register("crm_upload_opportunity_attachment",
            "Uploads a PDF/DOC/DOCX (max 10MB, base64-encoded) to an Opportunity, tagged to a stage. `stage` MUST " +
            "match the opportunity's CURRENT stage exactly — the server rejects any other value.",
            isWrite: true,
            Schema(("tenantId", "string", true), ("businessUnitId", "string", true), ("opportunityId", "string", true),
                   ("stage", "string", true), ("fileName", "string", true), ("fileDataBase64", "string", true),
                   ("description", "string", false)),
            async (a, ct) => await CrmTools.CrmUploadOpportunityAttachment(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: a.GetProperty("tenantId").GetGuid(), businessUnitId: a.GetProperty("businessUnitId").GetGuid(),
                opportunityId: a.GetProperty("opportunityId").GetGuid(), stage: a.GetProperty("stage").GetString()!,
                fileName: a.GetProperty("fileName").GetString()!, fileDataBase64: a.GetProperty("fileDataBase64").GetString()!,
                uploadedByUserId: currentUser.UserId, description: OptStr(a, "description"), ct: ct));

        // ── Sales — read ─────────────────────────────────────────────────

        Register("sales_list_products", "Lists CPQ products for a tenant/business unit, optionally filtered by status.",
            isWrite: false,
            Schema(("tenantId", "string", true), ("businessUnitId", "string", true), ("statusFilter", "string", false)),
            async (a, ct) => await SalesTools.SalesListProducts(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: a.GetProperty("tenantId").GetGuid(), businessUnitId: a.GetProperty("businessUnitId").GetGuid(),
                statusFilter: OptStr(a, "statusFilter"), ct: ct));

        Register("sales_get_product_detail", "Gets full product detail — attributes, cost tiers, bundle components, tags.",
            isWrite: false,
            Schema(("tenantId", "string", true), ("productId", "string", true)),
            async (a, ct) => await SalesTools.SalesGetProductDetail(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: a.GetProperty("tenantId").GetGuid(), productId: a.GetProperty("productId").GetGuid(), ct: ct));

        Register("sales_list_price_books", "Lists Price Books available for a business unit.",
            isWrite: false,
            Schema(("tenantId", "string", true), ("businessUnitId", "string", true)),
            async (a, ct) => await SalesTools.SalesListPriceBooks(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: a.GetProperty("tenantId").GetGuid(), businessUnitId: a.GetProperty("businessUnitId").GetGuid(), ct: ct));

        Register("sales_get_price_book_entries", "Lists priced entries in a specific Price Book.",
            isWrite: false,
            Schema(("tenantId", "string", true), ("priceBookId", "string", true)),
            async (a, ct) => await SalesTools.SalesGetPriceBookEntries(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: a.GetProperty("tenantId").GetGuid(), priceBookId: a.GetProperty("priceBookId").GetGuid(), ct: ct));

        Register("sales_get_quote_detail", "Gets full quote detail including all lines.",
            isWrite: false,
            Schema(("tenantId", "string", true), ("quoteId", "string", true)),
            async (a, ct) => await SalesTools.SalesGetQuoteDetail(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: a.GetProperty("tenantId").GetGuid(), quoteId: a.GetProperty("quoteId").GetGuid(), ct: ct));

        // ── Sales — write ────────────────────────────────────────────────

        Register("sales_create_quote",
            "Creates a new Quote. Quote number is generated server-side automatically — never invent one. " +
            "A priceBookId should be chosen before creating the quote whenever possible.",
            isWrite: true,
            Schema(("tenantId", "string", true), ("businessUnitId", "string", true), ("validUntil", "string", true),
                   ("opportunityId", "string", false), ("notes", "string", false), ("accountId", "string", false),
                   ("contactId", "string", false), ("salesRepUserId", "string", false), ("priceBookId", "string", false)),
            async (a, ct) => await SalesTools.SalesCreateQuote(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: a.GetProperty("tenantId").GetGuid(), businessUnitId: a.GetProperty("businessUnitId").GetGuid(),
                validUntil: DateOnly.Parse(a.GetProperty("validUntil").GetString()!),
                opportunityId: OptGuid(a, "opportunityId"), notes: OptStr(a, "notes"), accountId: OptGuid(a, "accountId"),
                contactId: OptGuid(a, "contactId"), salesRepUserId: OptGuid(a, "salesRepUserId"),
                priceBookId: OptGuid(a, "priceBookId"), ct: ct));

        Register("sales_add_quote_line",
            "Adds a line to an existing Quote. priceBookId is REQUIRED — omitting it produces an unpriced manual " +
            "line, which is essentially never what's wanted. Always use the SAME priceBookId the quote was created with.",
            isWrite: true,
            Schema(("tenantId", "string", true), ("businessUnitId", "string", true), ("quoteId", "string", true),
                   ("description", "string", true), ("quantity", "integer", true), ("unitPrice", "number", true),
                   ("priceBookId", "string", true), ("productId", "string", false)),
            async (a, ct) =>
            {
                await SalesTools.SalesAddQuoteLine(
                    context: Ctx(), api: _api, tenantSlug: Slug(),
                    tenantId: a.GetProperty("tenantId").GetGuid(), businessUnitId: a.GetProperty("businessUnitId").GetGuid(),
                    quoteId: a.GetProperty("quoteId").GetGuid(), description: a.GetProperty("description").GetString()!,
                    quantity: a.GetProperty("quantity").GetInt32(), unitPrice: a.GetProperty("unitPrice").GetDecimal(),
                    priceBookId: a.GetProperty("priceBookId").GetGuid(), productId: OptGuid(a, "productId"), ct: ct);
                return null;
            });

        return this;
    }

    private static string Schema(params (string Name, string Type, bool Required)[] props)
    {
        var properties = string.Join(",", props.Select(p => $"\"{p.Name}\":{{\"type\":\"{p.Type}\"}}"));
        var required = string.Join(",", props.Where(p => p.Required).Select(p => $"\"{p.Name}\""));
        return $$"""{"type":"object","properties":{{{properties}}},"required":[{{required}}]}""";
    }

    private void Register(string name, string description, bool isWrite, string schema,
        Func<JsonElement, CancellationToken, Task<object?>> invoke) =>
        _tools[name] = (description, isWrite, schema, invoke);

    public IReadOnlyList<AiToolDefinition> ListDefinitions() =>
        _tools.Select(t => new AiToolDefinition(t.Key, t.Value.Description, t.Value.Schema)).ToList();

    public bool IsWriteTool(string name) => _tools.TryGetValue(name, out var t) && t.IsWrite;

    public Task<object?> InvokeAsync(string name, JsonElement args, CancellationToken ct) =>
        _tools.TryGetValue(name, out var t) ? t.Invoke(args, ct) : throw new InvalidOperationException($"Unknown tool: {name}");
}