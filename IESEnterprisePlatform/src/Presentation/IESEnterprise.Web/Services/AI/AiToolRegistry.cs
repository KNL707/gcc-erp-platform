using DocumentFormat.OpenXml.Wordprocessing;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.McpServer;
using IESEnterprise.McpServer.Services;
using IESEnterprise.McpServer.Tools;
using IESEnterprise.Web.Auth;
using System.Text.Json;
using IESEnterprise.Platform.SharedKernel.Provenance;

namespace IESEnterprise.Web.Services.Ai;

public sealed class AiToolRegistry(
    IHttpClientFactory factory, BearerTokenAccessor tokenAccessor,
    TenantSlugAccessor slugAccessor, ICurrentUserContext currentUser,
    ActiveBusinessUnitAccessor buAccessor)
{
    private readonly McpApiClient _api = new(factory.CreateClient("api"));

    private readonly Dictionary<string, (string Description, bool IsWrite, string Schema,
        Func<JsonElement, CancellationToken, Task<object?>> Invoke,
        Func<JsonElement, CancellationToken, Task<AiPendingAction>>? BuildPendingAction)> _tools = new();
    private static readonly string[] SuperAdminRoleNames =
        [
            "Tenant / Platform Admin",
            "Security Administrator",
            "CRM System Administrator",
        ];

    private static readonly (string RoleNameContains, string ToolPrefix)[] RoleScopeMap =
    [
          ("crm", "crm_"),
            ("sales", "sales_"),
            ("campaign", "campaign_"),
            ("marketing", "marketing_"),
      ];
    /// <summary>
    /// Resolves the tool names the CURRENT user's roles allow, by prefix
    /// convention. Public so W2 can call this instead of a per-screen
    /// AllowedTools list (W1 constraint: this session only builds the
    /// resolution, does not remove the old per-screen mechanism).
    /// </summary>
    public IReadOnlySet<string> ResolveAllowedToolNames()
    {
        var roles = currentUser.Roles;

        if (roles.Any(r => SuperAdminRoleNames.Contains(r, StringComparer.OrdinalIgnoreCase)))
            return _tools.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var allowedPrefixes = RoleScopeMap
            .Where(m => roles.Any(r => r.Contains(m.RoleNameContains, StringComparison.OrdinalIgnoreCase)))
            .Select(m => m.ToolPrefix)
            .ToList();

        return _tools.Keys
            .Where(name => allowedPrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
    public AiToolRegistry Build()
    {
        McpToolContext Ctx() => new(tokenAccessor.Token
            ?? throw new InvalidOperationException("No bearer token available for this circuit."));
        string Slug() => slugAccessor.Slug
            ?? throw new InvalidOperationException("No tenant slug available for this circuit.");
        Guid Tenant() => currentUser.TenantId.Value;
        Guid Bu()
        {
            var bu = buAccessor.BusinessUnitId;
            if (bu == Guid.Empty)
                throw new InvalidOperationException(
                "No active Business Unit selected — MainLayout has not populated ActiveBusinessUnitAccessor yet.");

            // W1 defense-in-depth (session constraint): re-validate the active
            // BU is actually in the user's AllowedBusinessUnitIds, rather than
            // trusting ActiveBusinessUnitAccessor alone. Centralized here since
            // every tool already calls Bu() — covers all of them in one place
            // instead of repeating this per Register() call.
            if (currentUser.AllowedBusinessUnitIds.Count > 0
                && !currentUser.AllowedBusinessUnitIds.Contains(bu))
            {
                throw new InvalidOperationException(
                $"Active Business Unit '{bu}' is not in the current user's allowed set — refusing tool dispatch.");
            }

            return bu;
        }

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

        async Task<string> AccountLabelAsync(Guid? id, CancellationToken ct)
        {
            if (id is null) return "(none)";
            try
            {
                var acc = await _api.GetAccountDetailAsync(tokenAccessor.Token ?? "", Slug(), Tenant(), id.Value, ct);
                return string.IsNullOrWhiteSpace(acc?.Name) ? id.Value.ToString() : acc!.Name;
            }
            catch { return id.Value.ToString(); }
        }
        async Task<string> ContactLabelAsync(Guid? id, CancellationToken ct)
        {
            if (id is null) return "(none)";
            try
            {
                var list = await _api.ListContactsForPickerAsync(tokenAccessor.Token ?? "", Slug(), Tenant(), Bu(), ct) ?? [];
                var match = list.FirstOrDefault(c => c.ContactId == id.Value);
                return string.IsNullOrWhiteSpace(match?.FullName) ? id.Value.ToString() : match!.FullName;
            }
            catch { return id.Value.ToString(); }
        }
        async Task<IESEnterprise.McpServer.Services.OpportunitySummaryDto?> FindOpportunityAsync(Guid opportunityId, CancellationToken ct)
        {
            try
            {
                var list = await _api.ListOpportunitiesAsync(tokenAccessor.Token ?? "", Slug(), Tenant(), Bu(), ct);
                return list?.FirstOrDefault(o => o.OpportunityId == opportunityId);
            }
            catch { return null; }
        }
        async Task<string> OpportunityLabelAsync(Guid? id, CancellationToken ct)
        {
            if (id is null) return "(none)";
            var o = await FindOpportunityAsync(id.Value, ct);
            return string.IsNullOrWhiteSpace(o?.Title) ? id.Value.ToString() : o!.Title!;
        }
        async Task<string> ProductLabelAsync(Guid? id, CancellationToken ct)
        {
            if (id is null) return "(none)";
            try
            {
                var p = await _api.GetProductDetailAsync(tokenAccessor.Token ?? "", Slug(), Tenant(), id.Value, ct);
                return p is null || string.IsNullOrWhiteSpace(p.Name) ? id.Value.ToString() : p.Name;
            }
            catch { return id.Value.ToString(); }
        }
        async Task<string> QuoteLabelAsync(Guid? id, CancellationToken ct)
        {
            if (id is null) return "(none)";
            try
            {
                var q = await _api.GetQuoteDetailAsync(tokenAccessor.Token ?? "", Slug(), Tenant(), id.Value, ct);
                return q is null || string.IsNullOrWhiteSpace(q.QuoteNumber) ? id.Value.ToString() : q.QuoteNumber;
            }
            catch { return id.Value.ToString(); }
        }
        async Task<string> PriceBookLabelAsync(Guid? id, CancellationToken ct)
        {
            if (id is null) return "(none)";
            try
            {
                var books = await _api.ListPriceBooksAsync(tokenAccessor.Token ?? "", Slug(), Tenant(), Bu(), ct) ?? [];
                var match = books.FirstOrDefault(b => b.PriceBookId == id.Value);
                return match is null || string.IsNullOrWhiteSpace(match.Name) ? id.Value.ToString() : match.Name;
            }
            catch { return id.Value.ToString(); }
        }

        static string SummarizeHtml(string html)
        {
            // Remove HTML tags and decode entities, then truncate to reasonable preview length
            var withoutTags = System.Text.RegularExpressions.Regex.Replace(html, "<[^>]*>", " ");
            var decoded = System.Net.WebUtility.HtmlDecode(withoutTags);
            var trimmed = System.Text.RegularExpressions.Regex.Replace(decoded, @"\s+", " ").Trim();
            return Truncate(trimmed, 200);
        }

        static string Truncate(string text, int maxLength)
        {
            if (text == null || text.Length <= maxLength)
                return text ?? string.Empty;
            return text.Substring(0, maxLength) + "...";
        }

        // ── CRM — read ────────────────────────────────────────────────────

        Register("crm_list_leads", "Lists CRM leads for the current tenant/business unit, optionally filtered by status.",
            isWrite: false,
            Schema(("statusFilter", "string", false)),
            async (a, ct) => await CrmTools.CrmListLeads(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: Tenant(), businessUnitId: Bu(), statusFilter: OptStr(a, "statusFilter"), ct: ct));

        Register("crm_get_lead_detail", "Gets a single lead with linked Account/Contact flattened in.",
            isWrite: false,
            Schema(("leadId", "string", true)),
            async (a, ct) => await CrmTools.CrmGetLeadDetail(
                context: Ctx(), api: _api, tenantSlug: Slug(),
                tenantId: Tenant(), leadId: a.GetProperty("leadId").GetGuid(), ct: ct));

        Register("crm_list_accounts", "Lists CRM accounts for the current tenant/business unit.",
            isWrite: false, Schema(),
            async (a, ct) => await CrmTools.CrmListAccounts(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(), ct: ct));

        Register("crm_list_contacts",
           "Lists CRM contacts (ContactId, FullName, Email, Phone, AccountName). " +
           "ALWAYS pass emailFilter when the user names an email — returns only matching rows (avoids truncation). " +
           "Use only ContactId values from the result when calling crm_create_lead. Never invent GUIDs. " +
           "After a match, call crm_create_lead with that contactId so name/account are copied from the Contact.",
           isWrite: false,
           Schema(("emailFilter", "string", false)),
           async (a, ct) => await CrmTools.CrmListContacts(
               context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
               emailFilter: OptStr(a, "emailFilter"), ct: ct));

        Register("crm_list_opportunity_attachments", "Lists documents attached to an Opportunity's stages (metadata only).",
            isWrite: false,
            Schema(("opportunityId", "string", true), ("stage", "string", false)),
            async (a, ct) => await CrmTools.CrmListOpportunityAttachments(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(),
                opportunityId: a.GetProperty("opportunityId").GetGuid(), stage: OptStr(a, "stage"), ct: ct));

        Register("crm_get_pipeline_snapshot",
                "Gets a pipeline snapshot (open opportunities grouped by stage, with counts and total estimated value) " +
                "derived directly from live Opportunity data — NOT the SalesPipelineEntry projection, which can be stale " +
                "or missing for opportunities not created via lead conversion.",
                isWrite: false, Schema(),
                async (a, ct) => await CrmResources.PipelineResource(
        context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(), ct: ct));

        // P5-05 — read-only duplicate scan
        Register("crm_find_duplicate_candidates",
            "Finds possible duplicate Leads, Contacts, and Accounts by email, phone, company, or name. " +
            "Call BEFORE crm_convert_lead or crm_create_lead when the person/company might already exist. " +
            "Returns ranked candidates with match reasons — does not merge or convert.",
            isWrite: false,
            Schema(("email", "string", false), ("phone", "string", false), ("company", "string", false),
                   ("firstName", "string", false), ("lastName", "string", false), ("excludeLeadId", "string", false)),
            async (a, ct) => await CrmDedupTools.CrmFindDuplicateCandidates(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                email: OptStr(a, "email"), phone: OptStr(a, "phone"), company: OptStr(a, "company"),
                firstName: OptStr(a, "firstName"), lastName: OptStr(a, "lastName"),
                excludeLeadId: OptGuid(a, "excludeLeadId"), ct: ct));

        // ── CRM — write ──────────────────────────────────────────────────

        Register("crm_create_lead",
        "Creates a new CRM lead. Required args: description, source. " +
        "When the user gives an email that may already exist: FIRST call crm_list_contacts with emailFilter set to that email; " +
        "if a row is returned, pass its ContactId as contactId (server copies name/email/phone/company and links Account — do not also pass accountId). " +
        "Only invent a new person (firstName/lastName/email/…) when crm_list_contacts returns no match. " +
        "contactId MUST come from crm_list_contacts — never invent GUIDs. " +
        "source must be a LeadSource enum name: WebsiteInquiry, CampaignResponse, Referral, TradeShow, ColdOutreach, PartnerChannel, InboundCall, or WhatsApp. " +
        "For email-sourced leads use InboundCall (not \"Email\" — that maps to Unknown). " +
        "Do NOT ask for agentId, userId, createdBy, or login email — the authenticated user is taken from the session token. " +
        "Once description, source, and either contactId or new-person fields are known, call this tool promptly — do not only describe the plan.",
        isWrite: true,
        Schema(("description", "string", true), ("source", "string", true),
               ("accountId", "string", false), ("contactId", "string", false),
               ("firstName", "string", false), ("lastName", "string", false), ("email", "string", false),
               ("phone", "string", false), ("company", "string", false), ("jobTitle", "string", false),
               ("country", "string", false), ("city", "string", false), ("priority", "string", false),
               ("estimatedBudget", "number", false)),
        async (a, ct) => await CrmTools.CrmCreateLead(
            context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
            description: a.GetProperty("description").GetString()!, source: a.GetProperty("source").GetString()!,
            accountId: OptGuid(a, "accountId"), contactId: OptGuid(a, "contactId"),
            firstName: OptStr(a, "firstName"), lastName: OptStr(a, "lastName"), email: OptStr(a, "email"),
            phone: OptStr(a, "phone"), company: OptStr(a, "company"), jobTitle: OptStr(a, "jobTitle"),
            country: OptStr(a, "country"), city: OptStr(a, "city"), priority: OptStr(a, "priority") ?? "Medium",
            estimatedBudget: OptDec(a, "estimatedBudget"), ct: ct),
        buildPendingAction: async (a, ct) =>
        {
            var diffs = new List<AiFieldDiff>
            {
                        new("Source", null, a.GetProperty("source").GetString()),
                        new("Description", null, Truncate(a.GetProperty("description").GetString() ?? "", 120)),
            };
            var name = $"{OptStr(a, "firstName") ?? ""} {OptStr(a, "lastName") ?? ""}".Trim();
            if (!string.IsNullOrEmpty(name))
                diffs.Add(new AiFieldDiff("Name", null, name));
            if (OptStr(a, "company") is { } company)
                diffs.Add(new AiFieldDiff("Company", null, company));
            if (OptStr(a, "email") is { } email)
                diffs.Add(new AiFieldDiff("Email", null, email));
            if (OptGuid(a, "contactId") is { } cid)
                diffs.Add(new AiFieldDiff("ContactId", null, cid.ToString()));

            var summary = OptGuid(a, "contactId") is not null
                ? "Creates a new CRM lead linked to an existing Contact (name/account filled by server)."
                : "Creates a new CRM lead in the active business unit.";

            return new AiPendingAction(
                "crm_create_lead",
                [new AiEntityDiffGroup("Lead", null, IsNewEntity: true, diffs)],
                summary);
        });

        Register("crm_convert_lead",
            "Converts a QUALIFIED lead into an Opportunity. " +
            "PRECONDITION: lead status must already be Qualified — if status is New, call qualification/qualify first (or tell the user to Qualify in the UI), then convert. " +
            "Do not retry convert on a New lead. " +
            "If createContact is true, a Contact may be auto-created from the lead's fields — tell the user before calling. " +
            "Required: leadId, opportunityTitle.",
            isWrite: true,
        Schema(("leadId", "string", true), ("opportunityTitle", "string", true), ("accountId", "string", false),
               ("currency", "string", false), ("estimatedValue", "number", false), ("expectedCloseDate", "string", false),
               ("createAccount", "boolean", false), ("newAccountName", "string", false), ("newAccountType", "string", false),
               ("createContact", "boolean", false), ("contactFirstName", "string", false), ("contactLastName", "string", false),
               ("contactEmail", "string", false), ("contactPhone", "string", false)),
        async (a, ct) => await CrmTools.CrmConvertLead(
            context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
            leadId: a.GetProperty("leadId").GetGuid(), opportunityTitle: a.GetProperty("opportunityTitle").GetString()!,
            accountId: OptGuid(a, "accountId"), currency: OptStr(a, "currency"), estimatedValue: OptDec(a, "estimatedValue"),
            expectedCloseDate: a.TryGetProperty("expectedCloseDate", out var ecd) && ecd.ValueKind != JsonValueKind.Null
                ? ecd.GetDateTimeOffset() : null,
            createAccount: OptBool(a, "createAccount"), newAccountName: OptStr(a, "newAccountName"),
            newAccountType: OptStr(a, "newAccountType") ?? "Prospect",
            createContact: OptBool(a, "createContact"), contactFirstName: OptStr(a, "contactFirstName"),
            contactLastName: OptStr(a, "contactLastName"), contactEmail: OptStr(a, "contactEmail"),
            contactPhone: OptStr(a, "contactPhone"), ct: ct),
        buildPendingAction: async (a, ct) =>
        {
            var leadId = a.GetProperty("leadId").GetGuid();
            var current = await CrmTools.CrmGetLeadDetail(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), leadId: leadId, ct: ct);

            var groups = new List<AiEntityDiffGroup>
            {
                new("Lead", leadId, IsNewEntity: false,
                [
                    new AiFieldDiff("Status", current?.Status ?? "Qualified", "Converted"),
                ])
            };

            var opportunityTitle = a.GetProperty("opportunityTitle").GetString()!;
            var estValue = OptDec(a, "estimatedValue");
            var opportunityDiffs = new List<AiFieldDiff> { new("Title", null, opportunityTitle) };
            if (estValue.HasValue)
                opportunityDiffs.Add(new AiFieldDiff("Estimated Value", null,
                    $"{OptStr(a, "currency") ?? ""} {estValue.Value:N0}".Trim()));
            var closeDate = a.TryGetProperty("expectedCloseDate", out var ecdEl) && ecdEl.ValueKind != JsonValueKind.Null
                ? ecdEl.GetDateTimeOffset() : (DateTimeOffset?)null;
            if (closeDate.HasValue)
                opportunityDiffs.Add(new AiFieldDiff("Expected Close Date", null, closeDate.Value.ToString("dd MMM yyyy")));
            groups.Add(new AiEntityDiffGroup("Opportunity", null, IsNewEntity: true, opportunityDiffs));

            var createAccount = OptBool(a, "createAccount");
            if (createAccount)
            {
                var accountName = OptStr(a, "newAccountName") ?? current?.Company ?? opportunityTitle;
                groups.Add(new AiEntityDiffGroup("Account", null, IsNewEntity: true,
                [
                    new AiFieldDiff("Name", null, accountName),
                    new AiFieldDiff("Type", null, OptStr(a, "newAccountType") ?? "Prospect"),
                ]));
            }

            var createContact = OptBool(a, "createContact");
            // Mirrors the server's own condition (rule 5.25/#49): a Contact is
            // only auto-created when requested AND the lead genuinely has none.
            var willCreateContact = createContact && current?.ContactId is null;
            if (willCreateContact)
            {
                var fn = OptStr(a, "contactFirstName") ?? current?.FirstName ?? "Unknown";
                var ln = OptStr(a, "contactLastName") ?? current?.LastName ?? "";
                groups.Add(new AiEntityDiffGroup("Contact", null, IsNewEntity: true,
                [
                    new AiFieldDiff("Name", null, $"{fn} {ln}".Trim()),
                    new AiFieldDiff("Email", null, OptStr(a, "contactEmail") ?? current?.Email ?? "(none)"),
                    new AiFieldDiff("Phone", null, OptStr(a, "contactPhone") ?? current?.Phone ?? "(none)"),
                ]));
            }

            return new AiPendingAction(
                "crm_convert_lead", groups,
                willCreateContact
                    ? "This conversion will also auto-create a Contact from the lead's own captured data (rule #49)."
                    : "Converts this qualified lead into a new Opportunity.");
        });

        Register("crm_set_lead_qualification",
            "Sets a lead's Readiness Score (0-100) and Purchase Likelihood (Low/Medium/High). Linking a new " +
            "accountId when the lead has no Contact yet may auto-create one from the lead's own data.",
            isWrite: true,
            Schema(("leadId", "string", true), ("readinessScore", "integer", false),
                   ("purchaseLikelihood", "string", false), ("accountId", "string", false)),
            async (a, ct) =>
            {
                await CrmTools.CrmSetLeadQualification(
                    context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                    leadId: a.GetProperty("leadId").GetGuid(), readinessScore: OptInt(a, "readinessScore"),
                    purchaseLikelihood: OptStr(a, "purchaseLikelihood"), accountId: OptGuid(a, "accountId"), ct: ct);
                return null;
            },
            buildPendingAction: async (a, ct) =>
            {
                var leadId = a.GetProperty("leadId").GetGuid();
                var current = await CrmTools.CrmGetLeadDetail(
                    context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), leadId: leadId, ct: ct);

                var proposedScore = OptInt(a, "readinessScore");
                var proposedLikelihood = OptStr(a, "purchaseLikelihood");
                var proposedAccountId = OptGuid(a, "accountId");

                var leadDiffs = new List<AiFieldDiff>();
                if (proposedScore.HasValue)
                    leadDiffs.Add(new AiFieldDiff("Readiness Score",
                        current?.ReadinessScore?.ToString() ?? "(not set)", proposedScore.Value.ToString()));
                if (!string.IsNullOrWhiteSpace(proposedLikelihood))
                    leadDiffs.Add(new AiFieldDiff("Purchase Likelihood",
                        current?.PurchaseLikelihood ?? "(not set)", proposedLikelihood));

                var isNewAccountLink = proposedAccountId.HasValue && proposedAccountId != current?.AccountId;
                if (isNewAccountLink)
                    leadDiffs.Add(new AiFieldDiff("Linked Account",
                        current?.AccountName ?? "(none)", proposedAccountId.ToString()!));

                var groups = new List<AiEntityDiffGroup> { new("Lead", leadId, IsNewEntity: false, leadDiffs) };

                // Mirrors the server's own condition (rule 5.29/#49) exactly: linking
                // a new Account when the lead has no Contact yet.
                var willAutoCreateContact = isNewAccountLink && current?.ContactId is null;
                if (willAutoCreateContact)
                {
                    var fn = current?.FirstName ?? "Unknown";
                    var ln = current?.LastName ?? "";
                    groups.Add(new AiEntityDiffGroup("Contact", null, IsNewEntity: true,
                    [
                        new AiFieldDiff("Name", null, $"{fn} {ln}".Trim()),
                        new AiFieldDiff("Email", null, current?.Email ?? "(none)"),
                        new AiFieldDiff("Phone", null, current?.Phone ?? "(none)"),
                    ]));
                }

                return new AiPendingAction(
                    "crm_set_lead_qualification", groups,
                    willAutoCreateContact
                        ? "Linking this Account will also create a new Contact since the lead has none yet (rule #49)."
                        : "Updates this lead's qualification fields.");
            });

        Register("crm_advance_opportunity_stage",
            "Advances an Opportunity to a new stage. Fails with a specific message naming a required document tag " +
            "if the stage-gate requirement isn't met — read that message and call crm_upload_opportunity_attachment first.",
            isWrite: true,
            Schema(("opportunityId", "string", true), ("newStage", "string", true)),
        async (a, ct) =>
        {
            await CrmTools.CrmAdvanceOpportunityStage(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                opportunityId: a.GetProperty("opportunityId").GetGuid(), newStage: a.GetProperty("newStage").GetString()!,
                changedByUserId: currentUser.UserId, changedByUserName: currentUser.DisplayName, ct: ct);
            return null;
        },
        buildPendingAction: async (a, ct) =>
        {
            var opportunityId = a.GetProperty("opportunityId").GetGuid();
            var newStage = a.GetProperty("newStage").GetString()!;
            var current = await FindOpportunityAsync(opportunityId, ct);
            var diffs = new List<AiFieldDiff>
            {
                new("Title", null, current?.Title ?? "(not loaded)"),
                new("Stage", current?.Status ?? "(current)", newStage),
                new("Account", null, await AccountLabelAsync(current?.AccountId, ct)),
                new("Contact", null, await ContactLabelAsync(current?.ContactId, ct)),
                new("Estimated value", null,
                    current?.EstimatedValue is decimal val
                        ? $"{current!.Currency ?? "AED"} {val:N0}" : "(not set)"),
                new("Expected close date", null,
                    current?.ExpectedCloseDate is DateTimeOffset ecd
                        ? ecd.ToString("dd MMM yyyy") : "(not set)"),
            };
            if (current?.CreatedAt is DateTimeOffset created)
                diffs.Add(new AiFieldDiff("Created", null, created.ToString("dd MMM yyyy")));
            var title = current?.Title;
            var fromStage = current?.Status ?? "current stage";
            var rationale = string.IsNullOrWhiteSpace(title)
                ? $"Advance opportunity to stage '{newStage}'. Stage-gate document requirements still apply."
                : $"Advance '{title}' from {fromStage} → {newStage}. Stage-gate document requirements still apply.";
            return new AiPendingAction(
                "crm_advance_opportunity_stage",
                [new AiEntityDiffGroup("Opportunity", opportunityId, IsNewEntity: false, diffs)],
                rationale);
        });

        Register("crm_upload_opportunity_attachment",
            "Attaches a previously staged file to an Opportunity. attachmentUploadId comes from the staging upload UI/API — never invent one or pass base64.",
            isWrite: true,
            Schema(("opportunityId", "string", true), ("stage", "string", true),
                   ("attachmentUploadId", "string", true), ("description", "string", false)),
            async (a, ct) =>
            {
                await CrmTools.CrmUploadOpportunityAttachmentByStagingId(
                    context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                    opportunityId: a.GetProperty("opportunityId").GetGuid(),
                    stage: a.GetProperty("stage").GetString()!,
                    attachmentUploadId: a.GetProperty("attachmentUploadId").GetGuid(),
                    uploadedByUserId: currentUser.UserId,
                    description: OptStr(a, "description"), ct: ct);
                return null;
            },
            buildPendingAction: async (a, ct) =>
            {
                var opportunityId = a.GetProperty("opportunityId").GetGuid();
                var stage = a.GetProperty("stage").GetString()!;
                var uploadId = a.GetProperty("attachmentUploadId").GetGuid();
                // Optional: call meta endpoint for fileName
                var groups = new List<AiEntityDiffGroup>
                {
                    new("Opportunity", opportunityId, IsNewEntity: false,
                    [
                        new AiFieldDiff("Opportunity", null, await OpportunityLabelAsync(opportunityId, ct)),
                        new AiFieldDiff("Stage tag", null, stage),
                        new AiFieldDiff("Description", null, OptStr(a, "description") ?? "(none)"),
                        new AiFieldDiff("Staged upload", null, uploadId.ToString()),
                    ])
                };
                return new AiPendingAction(
                    "crm_upload_opportunity_attachment",
                    groups,
                    "Attaches a staged file to this opportunity. Stage tag must match the current pipeline stage.");
            });

        Register("crm_find_duplicate_candidates",
            "Read-only: finds possible duplicate leads by email/phone/company/name before convert.",
            isWrite: false,
            Schema(("leadId", "string", false), ("email", "string", false), ("phone", "string", false),
                   ("company", "string", false), ("firstName", "string", false), ("lastName", "string", false)),
            async (a, ct) => await CrmTools.CrmFindDuplicateCandidates(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                leadId: OptGuid(a, "leadId"), email: OptStr(a, "email"), phone: OptStr(a, "phone"),
                company: OptStr(a, "company"), firstName: OptStr(a, "firstName"), lastName: OptStr(a, "lastName"), ct: ct));



        // ── Sales — read ─────────────────────────────────────────────────

        Register("sales_list_products", "Lists CPQ products for the current tenant/business unit, optionally filtered by status.",
            isWrite: false, Schema(("statusFilter", "string", false)),
            async (a, ct) => await SalesTools.SalesListProducts(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                statusFilter: OptStr(a, "statusFilter"), ct: ct));

        Register("sales_get_product_detail", "Gets full product detail — attributes, cost tiers, bundle components, tags.",
            isWrite: false, Schema(("productId", "string", true)),
            async (a, ct) => await SalesTools.SalesGetProductDetail(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(),
                productId: a.GetProperty("productId").GetGuid(), ct: ct));

        Register("sales_list_price_books", "Lists Price Books available for the current business unit.",
            isWrite: false, Schema(),
            async (a, ct) => await SalesTools.SalesListPriceBooks(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(), ct: ct));

        Register("sales_get_price_book_entries", "Lists priced entries in a specific Price Book.",
            isWrite: false, Schema(("priceBookId", "string", true)),
            async (a, ct) => await SalesTools.SalesGetPriceBookEntries(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(),
                priceBookId: a.GetProperty("priceBookId").GetGuid(), ct: ct));

        Register("sales_get_quote_detail", "Gets full quote detail including all lines.",
            isWrite: false, Schema(("quoteId", "string", true)),
            async (a, ct) => await SalesTools.SalesGetQuoteDetail(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(),
                quoteId: a.GetProperty("quoteId").GetGuid(), ct: ct));

        // ── Sales — write ────────────────────────────────────────────────

        Register("sales_create_quote",
            "Creates a new Quote. Quote number is generated server-side automatically — never invent one. " +
            "A priceBookId should be chosen before creating the quote whenever possible.",
            isWrite: true,
            Schema(("validUntil", "string", true), ("opportunityId", "string", false), ("notes", "string", false),
                   ("accountId", "string", false), ("contactId", "string", false), ("salesRepUserId", "string", false),
                   ("priceBookId", "string", false)),
            async (a, ct) => await SalesTools.SalesCreateQuote(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                validUntil: DateOnly.Parse(a.GetProperty("validUntil").GetString()!),
                opportunityId: OptGuid(a, "opportunityId"), notes: OptStr(a, "notes"), accountId: OptGuid(a, "accountId"),
                contactId: OptGuid(a, "contactId"), salesRepUserId: OptGuid(a, "salesRepUserId"),
                priceBookId: OptGuid(a, "priceBookId"), ct: ct),
            buildPendingAction: async (a, ct) => new AiPendingAction(
                "sales_create_quote",
                [new AiEntityDiffGroup("Quote", null, IsNewEntity: true,
                [
                    new AiFieldDiff("Valid until", null, a.GetProperty("validUntil").GetString()),
                    new AiFieldDiff("Price book", null, await PriceBookLabelAsync(OptGuid(a, "priceBookId"), ct)),
                    new AiFieldDiff("Opportunity", null, await OpportunityLabelAsync(OptGuid(a, "opportunityId"), ct)),
                    new AiFieldDiff("Notes", null, OptStr(a, "notes") ?? "(none)"),
                ])],
                "Create a new DRAFT quote. It will not be issued or approved by this action."));

        Register("sales_add_quote_line",
            "Adds a catalogue-priced line to an existing Quote. productId AND priceBookId are REQUIRED: the price " +
            "is calculated server-side from the Price Book; manual-price lines are not allowed. Always use the SAME priceBookId the quote was created with.",
            isWrite: true,
            Schema(("quoteId", "string", true), ("description", "string", true), ("quantity", "integer", true),
                   ("unitPrice", "number", true), ("priceBookId", "string", true), ("productId", "string", true)),
            async (a, ct) =>
            {
                await SalesTools.SalesAddQuoteLine(
                    context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                    quoteId: a.GetProperty("quoteId").GetGuid(), description: a.GetProperty("description").GetString()!,
                    quantity: a.GetProperty("quantity").GetInt32(), unitPrice: a.GetProperty("unitPrice").GetDecimal(),
                    priceBookId: a.GetProperty("priceBookId").GetGuid(), productId: a.GetProperty("productId").GetGuid(), ct: ct);
                return null;
            },
            buildPendingAction: async (a, ct) =>
            {
                var quoteId = a.GetProperty("quoteId").GetGuid();
                return new AiPendingAction(
                    "sales_add_quote_line",
                    [new AiEntityDiffGroup("Quote line", quoteId, IsNewEntity: true,
                    [
                        new AiFieldDiff("Quote", null, await QuoteLabelAsync(quoteId, ct)),
                        new AiFieldDiff("Product", null, await ProductLabelAsync(a.GetProperty("productId").GetGuid(), ct)),
                        new AiFieldDiff("Quantity", null, a.GetProperty("quantity").GetInt32().ToString()),
                        new AiFieldDiff("Price book", null, await PriceBookLabelAsync(a.GetProperty("priceBookId").GetGuid(), ct)),
                        new AiFieldDiff("Unit price", null, "Calculated server-side from the Price Book"),
                    ])],
                    "Add a catalogue-priced line to this quote. Discount-approval rules still apply.");
            });
        Register("sales_set_quote_price_book",
    "Sets or changes an existing Quote's Price Book. Do this BEFORE adding lines if you want them " +
    "priced against a specific book — do not assume a price book passed at quote creation is still " +
    "in effect without confirming.",
    isWrite: true,
    Schema(("quoteId", "string", true), ("priceBookId", "string", true)),
    async (a, ct) =>
    {
        await SalesTools.SalesSetQuotePriceBook(
            context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
            quoteId: a.GetProperty("quoteId").GetGuid(), priceBookId: a.GetProperty("priceBookId").GetGuid(), ct: ct);
        return null;
    },
    buildPendingAction: async (a, ct) =>
    {
        var quoteId = a.GetProperty("quoteId").GetGuid();
        var priceBookId = a.GetProperty("priceBookId").GetGuid();
        return new AiPendingAction(
            "sales_set_quote_price_book",
            [new AiEntityDiffGroup("Quote", quoteId, IsNewEntity: false,
            [
                new AiFieldDiff("Quote", null, await QuoteLabelAsync(quoteId, ct)),
                new AiFieldDiff("Price book", "(current)", await PriceBookLabelAsync(priceBookId, ct)),
            ])],
            "Change the price book on this quote. Only allowed before any lines exist.");
    });

        Register("campaign_list_email_templates",
            "Lists email templates for the current tenant/business unit, including archived ones — check IsArchived on each result.",
            isWrite: false,
            Schema(),
            async (a, ct) => await CampaignTools.CampaignListEmailTemplates(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(), ct: ct));

        Register("campaign_get_email_template",
            "Gets a single email template's full content, including HtmlBody and PlainTextFallback.",
            isWrite: false,
            Schema(("templateId", "string", true)),
            async (a, ct) => await CampaignTools.CampaignGetEmailTemplate(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(),
                templateId: a.GetProperty("templateId").GetGuid(), ct: ct));

        Register("campaign_create_email_template",
            "Creates a new email template. htmlBody must be valid HTML suitable for an email client — inline " +
            "styles only, no <style> blocks, no external CSS, no <script> tags. This tool does NOT generate " +
            "content itself — draft the subject and HTML body yourself before calling this.",
            isWrite: true,
            Schema(("name", "string", true), ("subject", "string", true), ("htmlBody", "string", true),
                   ("plainTextFallback", "string", false)),
            async (a, ct) => await CampaignTools.CampaignCreateEmailTemplate(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                name: a.GetProperty("name").GetString()!, subject: a.GetProperty("subject").GetString()!,
                htmlBody: a.GetProperty("htmlBody").GetString()!, plainTextFallback: OptStr(a, "plainTextFallback"), ct: ct),
            buildPendingAction: async (a, ct) =>
            {
                var name = a.GetProperty("name").GetString()!;
                var subject = a.GetProperty("subject").GetString()!;
                var htmlBody = a.GetProperty("htmlBody").GetString()!;
                var plainText = OptStr(a, "plainTextFallback");

                var diffs = new List<AiFieldDiff>
                {
                            new("Name", null, name),
                            new("Subject", null, subject),
                            new("HTML Body (stripped preview)", null, SummarizeHtml(htmlBody)),
                };
                if (!string.IsNullOrWhiteSpace(plainText))
                    diffs.Add(new AiFieldDiff("Plain Text Fallback", null, Truncate(plainText, 200)));

                return new AiPendingAction(
                    "campaign_create_email_template",
                    [new AiEntityDiffGroup("Email Template", null, IsNewEntity: true, diffs)],
                    "Creates a new reusable email template. HTML body is shown here as stripped plain text " +
                    "for readability — the real template stores the full HTML you provided.");
            });

        Register("sales_issue_quote",
            "Issues a Draft quote (moves to Issued). Does NOT approve. Human approval remains a separate non-agent path.",
            isWrite: true,
            Schema(("quoteId", "string", true)),
                        async (a, ct) =>
                        {
                            await SalesQuoteAssistTools.SalesIssueQuote(
                                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                                quoteId: a.GetProperty("quoteId").GetGuid(), ct: ct);
                            return null;
                        },
            buildPendingAction: async (a, ct) =>
            {
                var quoteId = a.GetProperty("quoteId").GetGuid();
                return new AiPendingAction(
                    "sales_issue_quote",
                    [new AiEntityDiffGroup("Quote", quoteId, IsNewEntity: false,
                    [
                        new AiFieldDiff("Quote", null, await QuoteLabelAsync(quoteId, ct)),
                        new AiFieldDiff("Status", "Draft", "Issued"),
                    ])],
                    "Issues the quote. Does not approve discounts.");
            });

        Register("sales_add_bundle_to_quote",
            "Adds a product bundle (and components) to a quote using Price Book pricing. Does NOT approve the quote.",
            isWrite: true,
            Schema(("quoteId", "string", true), ("productBundleId", "string", true), ("priceBookId", "string", true),
                   ("quantity", "integer", true), ("groupName", "string", false)),
                        async (a, ct) =>
                        {
                            await SalesQuoteAssistTools.SalesAddBundleToQuote(
                                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                                quoteId: a.GetProperty("quoteId").GetGuid(),
                                productBundleId: a.GetProperty("productBundleId").GetGuid(),
                                priceBookId: a.GetProperty("priceBookId").GetGuid(),
                                quantity: a.GetProperty("quantity").GetInt32(),
                                groupName: OptStr(a, "groupName"), ct: ct);
                            return null;
                        },
            buildPendingAction: async (a, ct) =>
            {
                var quoteId = a.GetProperty("quoteId").GetGuid();
                return new AiPendingAction(
                    "sales_add_bundle_to_quote",
                    [new AiEntityDiffGroup("Quote", quoteId, IsNewEntity: false,
                    [
                        new AiFieldDiff("Quote", null, await QuoteLabelAsync(quoteId, ct)),
                        new AiFieldDiff("Bundle product", null, await ProductLabelAsync(a.GetProperty("productBundleId").GetGuid(), ct)),
                        new AiFieldDiff("Price book", null, await PriceBookLabelAsync(a.GetProperty("priceBookId").GetGuid(), ct)),
                        new AiFieldDiff("Quantity", null, a.GetProperty("quantity").GetInt32().ToString()),
                        new AiFieldDiff("Group name", null, OptStr(a, "groupName") ?? "(default)"),
                    ])],
                    "Adds a priced bundle to the quote.");
            });


        Register("campaign_archive_email_template",
            "Archives an email template so it no longer appears as selectable for new campaigns.",
            isWrite: true,
            Schema(("templateId", "string", true)),
            async (a, ct) =>
            {
                await CampaignTools.CampaignArchiveEmailTemplate(
                    context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                    templateId: a.GetProperty("templateId").GetGuid(), ct: ct);
                return null;
            },
            buildPendingAction: async (a, ct) =>
            {
                var templateId = a.GetProperty("templateId").GetGuid();
                var current = await CampaignTools.CampaignGetEmailTemplate(
                    context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), templateId: templateId, ct: ct);

                var wasArchived = current?.IsArchived == true;
                var diffs = new List<AiFieldDiff>
                {
                            new("Name", current?.Name ?? "(unknown)", current?.Name ?? "(unknown)"),
                            new("Archived", wasArchived ? "Yes" : "No", "Yes"),
                };

                return new AiPendingAction(
                    "campaign_archive_email_template",
                    [new AiEntityDiffGroup("Email Template", templateId, IsNewEntity: false, diffs)],
                    wasArchived
                        ? "This template is already archived — this action would have no effect."
                        : "This template will no longer be selectable for new campaigns.");
            });

        Register("campaign_unarchive_email_template",
                "Restores a previously archived email template.",
                isWrite: true,
                Schema(("templateId", "string", true)),
                async (a, ct) =>
                {
                    await CampaignTools.CampaignUnarchiveEmailTemplate(
                        context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                        templateId: a.GetProperty("templateId").GetGuid(), ct: ct);
                    return null;
                },
                buildPendingAction: async (a, ct) =>
                {
                    var templateId = a.GetProperty("templateId").GetGuid();
                    var current = await CampaignTools.CampaignGetEmailTemplate(
                        context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), templateId: templateId, ct: ct);

                    var wasArchived = current?.IsArchived == true;
                    var diffs = new List<AiFieldDiff>
                    {
                                new("Name", current?.Name ?? "(unknown)", current?.Name ?? "(unknown)"),
                                new("Archived", wasArchived ? "Yes" : "No", "No"),
                    };

                    return new AiPendingAction(
                        "campaign_unarchive_email_template",
                        [new AiEntityDiffGroup("Email Template", templateId, IsNewEntity: false, diffs)],
                        wasArchived
                            ? "This template will become selectable for new campaigns again."
                            : "This template is not currently archived — this action would have no effect.");
                });
        Register("campaign_list_segments",
    "Lists campaign segments (audience lists) for the current tenant/business unit.",
    isWrite: false,
    Schema(),
    async (a, ct) => await CampaignTools.CampaignListSegments(
        context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(), ct: ct));

        Register("campaign_create_segment",
            "Creates a DRAFT campaign audience segment (name + description). Does NOT add members and does NOT send. " +
            "sourceType: 1=DynamicCrm, 2=StaticList (prefer 2). externalReferenceId optional for StaticList.",
            isWrite: true,
            Schema(("name", "string", true), ("description", "string", false),
                   ("sourceType", "integer", false), ("externalReferenceId", "string", false)),
            async (a, ct) => await CampaignTools.CampaignCreateSegment(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                name: a.GetProperty("name").GetString()!,
                description: OptStr(a, "description") ?? "",
                sourceType: OptInt(a, "sourceType") ?? 2,
                externalReferenceId: OptStr(a, "externalReferenceId"),
                ct: ct),
            buildPendingAction: (a, ct) => Task.FromResult(new AiPendingAction(
                "campaign_create_segment",
                [new AiEntityDiffGroup("Campaign Segment", null, IsNewEntity: true,
                [
                    new AiFieldDiff("Name", null, a.GetProperty("name").GetString()),
                    new AiFieldDiff("Description", null, OptStr(a, "description") ?? "(none)"),
                    new AiFieldDiff("SourceType", null, (OptInt(a, "sourceType") ?? 2) == 1 ? "DynamicCrm" : "StaticList"),
                ])],
                "Creates a draft audience segment only — no members added, no email sent.")));


        Register("campaign_list_single_send_campaigns",
            "Lists single-send email campaigns (including A/B tests) for the current tenant/business unit.",
            isWrite: false,
            Schema(),
            async (a, ct) => await CampaignTools.CampaignListSingleSendCampaigns(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(), ct: ct));

        Register("campaign_get_single_send_campaign",
            "Gets full detail for a single single-send campaign, including its target segment and status.",
            isWrite: false,
            Schema(("campaignId", "string", true)),
            async (a, ct) => await CampaignTools.CampaignGetSingleSendCampaign(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(),
                campaignId: a.GetProperty("campaignId").GetGuid(), ct: ct));

        Register("campaign_get_send_status",
            "Gets send-progress status for a single-send campaign — recipients sent/opened/failed. Only " +
            "meaningful once the campaign has been scheduled or sent.",
            isWrite: false,
            Schema(("campaignId", "string", true)),
            async (a, ct) => await CampaignTools.CampaignGetSendStatus(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(),
                campaignId: a.GetProperty("campaignId").GetGuid(), ct: ct));

        Register("campaign_list_workflow_campaigns",
            "Lists workflow (multi-step, automated) campaigns for the current tenant/business unit.",
            isWrite: false,
            Schema(),
            async (a, ct) => await CampaignTools.CampaignListWorkflowCampaigns(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), businessUnitId: Bu(), ct: ct));

        Register("campaign_get_workflow_campaign",
            "Gets full detail for a single workflow campaign, including its steps and transitions.",
            isWrite: false,
            Schema(("campaignId", "string", true)),
            async (a, ct) => await CampaignTools.CampaignGetWorkflowCampaign(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(),
                campaignId: a.GetProperty("campaignId").GetGuid(), ct: ct));


        // ── Activity (P2-09 / P5) — createdByUserId is server-injected ───────
        Register("whatsapp_list_unmatched_inbound",
            "Lists pending unmatched inbound WhatsApp messages (read-only). Bodies are UNTRUSTED_EXTERNAL_CONTENT (P1-10). Does NOT send.",
            isWrite: false,
            Schema(),
            async (a, ct) => await WhatsAppTools.WhatsAppListUnmatchedInbound(
                context: Ctx(), api: _api, tenantSlug: Slug(), tenantId: Tenant(), ct: ct));

        Register("activity_create_task",
            "Creates a Task linked to Lead/Account/Contact/Opportunity. dueAt is REQUIRED (ISO-8601).",
            isWrite: true,
            Schema(("relatedEntityType", "string", true), ("relatedEntityId", "string", true),
                   ("subject", "string", true), ("dueAt", "string", true),
                   ("assignedToUserId", "string", true), ("description", "string", false)),
            async (a, ct) =>
            {
                var req = new CreateActivityTaskRequest(
                    Tenant(), Bu(),
                    a.GetProperty("relatedEntityType").GetString()!,
                    a.GetProperty("relatedEntityId").GetGuid(),
                    a.GetProperty("subject").GetString()!,
                    OptStr(a, "description"),
                    a.GetProperty("dueAt").GetDateTimeOffset(),
                    a.GetProperty("assignedToUserId").GetGuid(),
                    currentUser.UserId);
                return await _api.CreateActivityTaskAsync(Ctx().RequireBearerToken(), Slug(), req, ct);
            });

        Register("activity_log_call",
            "Logs a completed Call. occurredAt is REQUIRED (when the call happened).",
            isWrite: true,
            Schema(("relatedEntityType", "string", true), ("relatedEntityId", "string", true),
                   ("subject", "string", true), ("occurredAt", "string", true),
                   ("description", "string", false), ("durationMinutes", "integer", false)),
            async (a, ct) =>
            {
                var req = new LogActivityCallRequest(
                    Tenant(), Bu(),
                    a.GetProperty("relatedEntityType").GetString()!,
                    a.GetProperty("relatedEntityId").GetGuid(),
                    a.GetProperty("subject").GetString()!,
                    OptStr(a, "description"),
                    a.GetProperty("occurredAt").GetDateTimeOffset(),
                    OptInt(a, "durationMinutes"),
                    currentUser.UserId);
                return await _api.LogActivityCallAsync(Ctx().RequireBearerToken(), Slug(), req, ct);
            });

        Register("activity_schedule_call",
            "Schedules a future Call. scheduledAt is REQUIRED (ISO-8601).",
            isWrite: true,
            Schema(("relatedEntityType", "string", true), ("relatedEntityId", "string", true),
                   ("subject", "string", true), ("scheduledAt", "string", true),
                   ("assignedToUserId", "string", true), ("description", "string", false)),
            async (a, ct) =>
            {
                var req = new ScheduleActivityCallRequest(
                    Tenant(), Bu(),
                    a.GetProperty("relatedEntityType").GetString()!,
                    a.GetProperty("relatedEntityId").GetGuid(),
                    a.GetProperty("subject").GetString()!,
                    OptStr(a, "description"),
                    a.GetProperty("scheduledAt").GetDateTimeOffset(),
                    a.GetProperty("assignedToUserId").GetGuid(),
                    currentUser.UserId);
                return await _api.ScheduleActivityCallAsync(Ctx().RequireBearerToken(), Slug(), req, ct);
            });

        Register("activity_log_meeting",
            "Logs a completed Meeting. occurredAt is REQUIRED.",
            isWrite: true,
            Schema(("relatedEntityType", "string", true), ("relatedEntityId", "string", true),
                   ("subject", "string", true), ("occurredAt", "string", true),
                   ("description", "string", false), ("durationMinutes", "integer", false)),
            async (a, ct) =>
            {
                var req = new LogActivityMeetingRequest(
                    Tenant(), Bu(),
                    a.GetProperty("relatedEntityType").GetString()!,
                    a.GetProperty("relatedEntityId").GetGuid(),
                    a.GetProperty("subject").GetString()!,
                    OptStr(a, "description"),
                    a.GetProperty("occurredAt").GetDateTimeOffset(),
                    OptInt(a, "durationMinutes"),
                    currentUser.UserId);
                return await _api.LogActivityMeetingAsync(Ctx().RequireBearerToken(), Slug(), req, ct);
            });

        Register("activity_create_note",
            "Creates a Note activity linked to an entity (no due/occurred timestamp).",
            isWrite: true,
            Schema(("relatedEntityType", "string", true), ("relatedEntityId", "string", true),
                   ("subject", "string", true), ("description", "string", false)),
            async (a, ct) =>
            {
                var req = new CreateActivityNoteRequest(
                    Tenant(), Bu(),
                    a.GetProperty("relatedEntityType").GetString()!,
                    a.GetProperty("relatedEntityId").GetGuid(),
                    a.GetProperty("subject").GetString()!,
                    OptStr(a, "description"),
                    currentUser.UserId);
                return await _api.CreateActivityNoteAsync(Ctx().RequireBearerToken(), Slug(), req, ct);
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
    Func<JsonElement, CancellationToken, Task<object?>> invoke,
    Func<JsonElement, CancellationToken, Task<AiPendingAction>>? buildPendingAction = null) =>
    _tools[name] = (description, isWrite, schema, invoke, buildPendingAction);

    public IReadOnlyList<AiToolDefinition> ListDefinitions() =>
        _tools.Select(t => new AiToolDefinition(t.Key, t.Value.Description, t.Value.Schema)).ToList();

    public bool IsWriteTool(string name) =>
        _tools.TryGetValue(name, out var t) && t.IsWrite;

    public async Task<AiPendingAction> BuildPendingActionAsync(string name, JsonElement args, CancellationToken ct)
    {
        if (!_tools.TryGetValue(name, out var t))
            throw new InvalidOperationException($"Unknown tool: {name}");

        if (t.BuildPendingAction is not null)
            return await t.BuildPendingAction(args, ct);

        // No diff builder registered yet for this write tool — fall back to a
        // single "unknown entity" group showing raw args as proposed-only rows.
        // Matches the plan's own "creation, not a blank diff" framing for tools
        // that genuinely can't cheaply resolve a before-state.
        var fallbackDiffs = args.EnumerateObject()
            .Select(p => new AiFieldDiff(p.Name, null, p.Value.ToString()))
            .ToList();

        return new AiPendingAction(
            name,
            [new AiEntityDiffGroup("Unknown", null, IsNewEntity: true, fallbackDiffs)],
            "No structured before/after is available yet for this action — showing raw parameters.");
    }

    public Task<object?> InvokeAsync(string name, JsonElement args, CancellationToken ct) =>
        InvokeAsyncCore(name, args, provenance: null, ct);

    /// <summary>
    /// Sprint 1: pass WriteProvenance for AI write tools so McpApiClient stamps X-Ai-* headers.
    /// </summary>
    public Task<object?> InvokeAsync(
        string name, JsonElement args, WriteProvenance? provenance, CancellationToken ct) =>
        InvokeAsyncCore(name, args, provenance, ct);

    private async Task<object?> InvokeAsyncCore(
        string name, JsonElement args, WriteProvenance? provenance, CancellationToken ct)
    {
        if (!_tools.TryGetValue(name, out var t))
            throw new InvalidOperationException($"Unknown tool: {name}");

        // W1: independent scoping check at the dispatch boundary — does NOT
        // replace the calling AiAssistOrchestrator's own AllowedTools
        // allow-list (still in place; screen-level scoping is W2's job to
        // migrate off of, not this session's). This is defense in depth per
        // the session constraint — a screen's old AllowedTools might
        // (incorrectly) permit something the user's real role doesn't.
        if (!ResolveAllowedToolNames().Contains(name))
            throw new InvalidOperationException(
                $"Tool '{name}' is not available to the current user's role/data access scope.");

        _api.CurrentProvenance = provenance;
        try
        {
            return await t.Invoke(args, ct);
        }
        finally
        {
            _api.CurrentProvenance = null;
        }
    }
}