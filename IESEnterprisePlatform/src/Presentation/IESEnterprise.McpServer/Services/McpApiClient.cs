using System;
using System.Collections.Generic;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using IESEnterprise.Platform.SharedKernel.Provenance;

namespace IESEnterprise.McpServer.Services;

/// <summary>
/// HTTP client for IESEnterprise.Api, structurally identical in spirit to
/// IESEnterprise.Web/Services/ApiClient.cs — the MCP server is a Presentation-
/// layer consumer of the Api, nothing more. Zero business logic: no permission
/// checks, no BU-scope checks. Every method takes the caller's bearer token
/// AND tenantSlug explicitly, forwarding both verbatim.
///
/// tenantSlug is REQUIRED on every tenant-scoped call. Confirmed this session
/// (live test against TenantResolutionMiddleware.cs): the Api resolves tenant
/// via subdomain, then the X-Tenant-Slug header, then falls back to a JWT
/// "tenant_slug" claim last. This Api's access tokens are JWE-encrypted and
/// this project's client-side JWT decode cannot read them at all, so relying
/// on the claim fallback silently fails. Sending X-Tenant-Slug directly is
/// the proven, working path — do not remove it in favour of "the token
/// should just carry this" without re-verifying that assumption first.
///
/// DTOs are top-level records at the bottom of this file, per rule 5.18.
/// Partial: activity methods live in McpApiClient.Activity.cs (P2-09).
/// </summary>
public sealed partial class McpApiClient(HttpClient httpClient)
{
    // Sprint 1: optional provenance for AI write attribution. Set by AiToolRegistry
    // for the duration of a single InvokeAsync; cleared in finally. Not ambient across calls.
    public WriteProvenance? CurrentProvenance { get; set; }

    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };
    // GET / is excluded from tenant resolution entirely (confirmed in
    // TenantResolutionMiddleware.cs's ExcludedPathPrefixes — "/" is
    // explicitly listed for Aspire health probes). No tenantSlug parameter
    // needed here; adding one would be inconsistent with what the
    // middleware actually requires, not "more correct."
    public async Task<string> PingAsync(string bearerToken, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);

        using var response = await httpClient.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsStringAsync(ct);
    }

    // =========================================================================
    // CRM — Leads / Opportunities (Session B1)
    // Routes confirmed against the actual CrmEndpoints.cs uploaded this session.
    // =========================================================================

    public async Task<IReadOnlyList<LeadSummaryDto>?> ListLeadsAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid businessUnitId,
        string? status = null, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()), ("status", status));
        return await GetAsync<IReadOnlyList<LeadSummaryDto>>(bearerToken, tenantSlug, $"/api/crm/leads{qs}", ct);
    }

    public Task<LeadDetailDto?> GetLeadDetailAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid leadId, CancellationToken ct = default) =>
        GetAsync<LeadDetailDto>(bearerToken, tenantSlug, $"/api/crm/leads/{leadId}/detail?tenantId={tenantId}", ct);

    public async Task<IReadOnlyList<OpportunitySummaryDto>?> ListOpportunitiesAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return await GetAsync<IReadOnlyList<OpportunitySummaryDto>>(bearerToken, tenantSlug, $"/api/crm/opportunities{qs}", ct);
    }

    // =========================================================================
    // CRM — Accounts / Contacts (Session B2)
    // Routes confirmed against the actual CrmEndpoints.cs uploaded this session.
    // =========================================================================

    public async Task<IReadOnlyList<AccountResponse>?> ListAccountsAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return await GetAsync<IReadOnlyList<AccountResponse>>(bearerToken, tenantSlug, $"/api/crm/accounts{qs}", ct);
    }

    // Backs the crm://accounts/{accountId} resource. Calls GET /api/crm/accounts/{id}
    // directly (GetAccountQuery) — confirmed this is the SAME query the real
    // AccountResponse-returning endpoint uses, not a re-derived join.
    public Task<AccountResponse?> GetAccountDetailAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid accountId, CancellationToken ct = default) =>
        GetAsync<AccountResponse>(bearerToken, tenantSlug, $"/api/crm/accounts/{accountId}?tenantId={tenantId}", ct);

    // Deliberately calls /api/crm/contacts/picker, NOT /api/crm/contacts — per the
    // implementation plan's explicit instruction: reuse the SAME endpoint the
    // Existing-Contact picker UI already calls (ListContactsForPickerQuery), which
    // joins AccountName server-side. /api/crm/contacts (ListContactsByBusinessUnitQuery)
    // returns ContactSummaryDto with NO AccountName — a strictly worse dataset for
    // this tool's purpose. Do not "simplify" this to the plain /contacts endpoint.
    public async Task<IReadOnlyList<ContactPickerDto>?> ListContactsForPickerAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        return await GetAsync<IReadOnlyList<ContactPickerDto>>(
            bearerToken, tenantSlug, $"/api/crm/contacts/picker?tenantId={tenantId}&businessUnitId={businessUnitId}", ct);
    }

    // ------------------------------------------------------------------
    // Read helper.
    // ------------------------------------------------------------------

    private async Task<T?> GetAsync<T>(
        string bearerToken, string tenantSlug, string url, CancellationToken ct = default)
        where T : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        AddAuthAndTenantHeaders(request, bearerToken, tenantSlug);

        using var response = await httpClient.SendAsync(request, ct);
        await EnsureSuccessOrThrowWithBodyAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(_json, ct);
    }

    // ------------------------------------------------------------------
    // Write helpers. ONE consistent set for every write in this file — CRM
    // and Sales both route through these now. Previously Sales had its own
    // separate PostStructAsync<T,TResult>/PostAsync<T> pair using bare
    // .EnsureSuccessStatusCode(), which silently discarded error response
    // bodies (the exact bug class fixed for CRM in Session E1 — see
    // EnsureSuccessOrThrowWithBodyAsync below). Consolidated during this
    // session's merge so error handling is uniform everywhere, not
    // CRM-only.
    // ------------------------------------------------------------------

    private async Task<TResult> PostAsync<TRequest, TResult>(
        string bearerToken, string tenantSlug, string url, TRequest request, CancellationToken ct = default)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(request, options: _json)
        };
        AddAuthAndTenantHeaders(httpRequest, bearerToken, tenantSlug);

        using var response = await httpClient.SendAsync(httpRequest, ct);
        await EnsureSuccessOrThrowWithBodyAsync(response, ct);
        var result = await response.Content.ReadFromJsonAsync<TResult>(_json, ct);
        return result!;
    }

    // Void-returning POST — needed for AddQuoteLineAsync (Sales), which has
    // no meaningful response body. Same shape as PutAsync<TRequest> below,
    // just POST instead of PUT, so both HTTP verbs have a void-returning
    // option without forcing a caller to discard an unwanted TResult.
    private async Task PostAsync<TRequest>(
        string bearerToken, string tenantSlug, string url, TRequest request, CancellationToken ct = default)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(request, options: _json)
        };
        AddAuthAndTenantHeaders(httpRequest, bearerToken, tenantSlug);

        using var response = await httpClient.SendAsync(httpRequest, ct);
        await EnsureSuccessOrThrowWithBodyAsync(response, ct);
    }

    private async Task PutAsync<TRequest>(
        string bearerToken, string tenantSlug, string url, TRequest request, CancellationToken ct = default)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Put, url)
        {
            Content = JsonContent.Create(request, options: _json)
        };
        AddAuthAndTenantHeaders(httpRequest, bearerToken, tenantSlug);

        using var response = await httpClient.SendAsync(httpRequest, ct);
        await EnsureSuccessOrThrowWithBodyAsync(response, ct);
    }

    private async Task<TResult> PutAsync<TRequest, TResult>(
        string bearerToken, string tenantSlug, string url, TRequest request, CancellationToken ct = default)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Put, url)
        {
            Content = JsonContent.Create(request, options: _json)
        };
        AddAuthAndTenantHeaders(httpRequest, bearerToken, tenantSlug);

        using var response = await httpClient.SendAsync(httpRequest, ct);
        await EnsureSuccessOrThrowWithBodyAsync(response, ct);
        var result = await response.Content.ReadFromJsonAsync<TResult>(_json, ct);
        return result!;
    }

    // Mirrors ApiClient.cs's AddTenantHeader — sets BOTH headers in one
    // place so every call site (Get/Post/Put/multipart/raw-bytes) stays
    // consistent instead of each one separately remembering both lines.
    private void AddAuthAndTenantHeaders(
        HttpRequestMessage request, string bearerToken, string tenantSlug)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        if (!string.IsNullOrWhiteSpace(tenantSlug))
        {
            request.Headers.TryAddWithoutValidation("X-Tenant-Slug", tenantSlug);
        }

        // Sprint 1: stamp X-Ai-* only when caller set CurrentProvenance (D3/D5).
        var provenance = CurrentProvenance;
        if (provenance is null)
            return;

        if (!string.IsNullOrWhiteSpace(provenance.Origin))
            request.Headers.TryAddWithoutValidation("X-Change-Origin", provenance.Origin);

        if (provenance.CorrelationId is { } cid && cid != Guid.Empty)
            request.Headers.TryAddWithoutValidation("X-Ai-Correlation-Id", cid.ToString("D"));

        if (provenance.Path is { } path)
            request.Headers.TryAddWithoutValidation("X-Ai-Path", path.ToString());

        if (!string.IsNullOrWhiteSpace(provenance.Feature))
            request.Headers.TryAddWithoutValidation("X-Ai-Feature", provenance.Feature);

        if (provenance.RequestedByUserId is { } req && req != Guid.Empty)
            request.Headers.TryAddWithoutValidation("X-Ai-Requested-By", req.ToString("D"));

        if (provenance.ApprovedByUserId is { } appr && appr != Guid.Empty)
            request.Headers.TryAddWithoutValidation("X-Ai-Approved-By", appr.ToString("D"));

        if (provenance.ParentCorrelationId is { } parent && parent != Guid.Empty)
            request.Headers.TryAddWithoutValidation("X-Ai-Parent-Correlation-Id", parent.ToString("D"));
    }

    // Reads the response body BEFORE throwing on failure. Plain
    // .EnsureSuccessStatusCode() discards the body — that would silently
    // swallow exactly the CrmDomainException message a caller most needs
    // (e.g. AdvanceOpportunityStageHandler's stage-gate "a document tagged
    // 'X' must be uploaded first" text). Confirmed against the real error
    // shape in CrmEndpoints.cs: most endpoints return { "errors": [...] },
    // a few return a bare string — this handles both rather than assuming
    // one. Sales endpoints' actual error shape was NOT independently
    // confirmed (see Sales section note below) — this helper assumes the
    // same two shapes apply there too, unverified.
    private static async Task EnsureSuccessOrThrowWithBodyAsync(
        HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        var errors = new List<string>();

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("errors", out var errorsElement) &&
                errorsElement.ValueKind == JsonValueKind.Array)
            {
                errors.AddRange(errorsElement.EnumerateArray()
                    .Select(e => e.GetString())
                    .Where(s => s is not null)!);
            }
        }
        catch (JsonException)
        {
            // Not the {errors:[...]} shape — confirmed a handful of
            // endpoints (e.g. the tenantId-required checks) return a bare
            // string instead. Fall through and use the raw body as-is.
        }

        if (errors.Count == 0 && !string.IsNullOrWhiteSpace(body))
        {
            errors.Add(body.Trim('"'));
        }

        throw new McpApiCallException(
            (int)response.StatusCode,
            errors.Count > 0 ? errors : ["Request failed with no error detail returned."]);
    }

    private static string BuildQueryString(params (string Key, string? Value)[] parameters)
    {
        var present = parameters.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToList();
        return present.Count == 0
            ? string.Empty
            : "?" + string.Join("&", present.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));
    }

    // =========================================================================
    // CRM — Lead/Opportunity writes (Session E1)
    // Routes confirmed against the actual ApiClient.cs uploaded this session.
    // =========================================================================

    public Task<Guid> CreateLeadAsync(
        string bearerToken, string tenantSlug, CreateLeadRequest request, CancellationToken ct = default) =>
        PostAsync<CreateLeadRequest, Guid>(bearerToken, tenantSlug, "/api/crm/leads", request, ct);

    public Task<Guid> ConvertLeadAsync(
        string bearerToken, string tenantSlug, Guid leadId, ConvertLeadRequest request, CancellationToken ct = default) =>
        PutAsync<ConvertLeadRequest, Guid>(bearerToken, tenantSlug, $"/api/crm/leads/{leadId}/convert", request, ct);

    // Confirmed: this request has NO UserId field — TenantId travels as a
    // query-string parameter, not in the body. This command was never
    // affected by #52 (that bug lives in the separate QualifyLeadRequest/
    // QualifyLeadAsync pair, which is out of this session's scope).
    public Task SetLeadQualificationDetailsAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid leadId,
        SetLeadQualificationDetailsRequest request, CancellationToken ct = default) =>
        PutAsync(bearerToken, tenantSlug, $"/api/crm/leads/{leadId}/qualification?tenantId={tenantId}", request, ct);

    public Task AdvanceOpportunityStageAsync(
        string bearerToken, string tenantSlug, Guid opportunityId, AdvanceStageRequest request, CancellationToken ct = default) =>
        PutAsync(bearerToken, tenantSlug, $"/api/crm/opportunities/{opportunityId}/advance-stage", request, ct);

    // =========================================================================
    // CRM — Opportunity Attachments (Session E2)
    // Routes/shapes confirmed against the actual CrmEndpoints.cs/ApiClient.cs
    // uploaded this session.
    //
    // C2 CONFIRMED CLOSED: verified directly against the real
    // UploadOpportunityStageAttachmentHandler — the current-stage guard is
    // already in place server-side ("C2 fix (#51)" in that file's own
    // comment), throwing CrmDomainException when command.Stage doesn't match
    // opportunity.Status. UploadOpportunityAttachmentAsync below is fully
    // wired up as a callable tool in CrmTools.cs.
    // =========================================================================

    public Task<IReadOnlyList<AttachmentSummaryDto>?> ListOpportunityAttachmentsAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid opportunityId,
        string? stage = null, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()), ("stage", stage));
        return GetAsync<IReadOnlyList<AttachmentSummaryDto>>(
            bearerToken, tenantSlug, $"/api/crm/opportunities/{opportunityId}/attachments{qs}", ct);
    }

    // The download endpoint returns Results.File(...) — raw bytes with
    // Content-Type and Content-Disposition headers, NOT a JSON body. This
    // cannot go through GetAsync<T>'s JSON deserialization; built directly
    // against the raw HttpResponseMessage instead. Filename is read from
    // Content-Disposition (ASP.NET Core's Results.File sets this
    // automatically from the fileDownloadName argument) rather than assumed
    // from the request — confirmed this is the correct source by checking
    // how Results.File(download.FileData, download.ContentType,
    // download.FileName) populates the response in CrmEndpoints.cs.
    public async Task<AttachmentFileResult> DownloadOpportunityAttachmentAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid attachmentId, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"/api/crm/opportunities/attachments/{attachmentId}/download?tenantId={tenantId}");
        AddAuthAndTenantHeaders(request, bearerToken, tenantSlug);

        using var response = await httpClient.SendAsync(request, ct);
        await EnsureSuccessOrThrowWithBodyAsync(response, ct);

        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
            ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
            ?? $"attachment-{attachmentId}";
        var contentType = response.Content.Headers.ContentType?.MediaType
            ?? "application/octet-stream";

        return new AttachmentFileResult(fileName, contentType, bytes);
    }

    // Mirrors ApiClient.cs's UploadOpportunityAttachmentAsync exactly — same
    // MultipartFormDataContent construction, confirmed as "the working
    // approach for multipart in this Minimal API setup" per that method's
    // own doc comment. uploadedByUserId is a REQUIRED explicit parameter
    // (not sourced from a decoded token claim — that path is confirmed
    // unreliable this session, see CrmTools.cs's own notes on this).
    public async Task<Guid> UploadOpportunityAttachmentAsync(
        string bearerToken, string tenantSlug, Guid opportunityId, Guid tenantId, Guid businessUnitId,
        string stage, string fileName, byte[] fileData, Guid uploadedByUserId,
        string? uploadedByUserName = null, string? description = null, CancellationToken ct = default)
    {
        using var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(fileData);
        content.Add(fileContent, "file", fileName);
        content.Add(new StringContent(tenantId.ToString()), "tenantId");
        content.Add(new StringContent(businessUnitId.ToString()), "businessUnitId");
        content.Add(new StringContent(uploadedByUserId.ToString()), "uploadedByUserId");
        if (!string.IsNullOrWhiteSpace(uploadedByUserName))
        {
            content.Add(new StringContent(uploadedByUserName.Trim()), "uploadedByUserName");
        }
        content.Add(new StringContent(stage), "stage");
        if (!string.IsNullOrWhiteSpace(description))
        {
            content.Add(new StringContent(description.Trim()), "description");
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"/api/crm/opportunities/{opportunityId}/attachments")
        {
            Content = content
        };
        AddAuthAndTenantHeaders(request, bearerToken, tenantSlug);

        using var response = await httpClient.SendAsync(request, ct);
        await EnsureSuccessOrThrowWithBodyAsync(response, ct);

        var result = await response.Content.ReadFromJsonAsync<Guid>(_json, ct);
        return result;
    }

    // =========================================================================
    // SALES — Products / Price Books / Quotes (Session D2/D3)
    //
    // Routes and DTOs below CONFIRMED against the real ApiClient.cs uploaded
    // this session, for every method this project actually calls. Two
    // rounds of placeholder guessing (first an entirely invented SalesTools
    // file, then reconstructed DTOs from bare ENC0033 error names) were both
    // wrong in multiple fields each — replaced with verified shapes here.
    //
    // NOTE — one thing this file-level check cannot confirm: SalesTools.cs's
    // own comment claims "Hard gate cleared per D1: CreateQuoteCommand no
    // longer accepts a client-supplied QuoteNumber" (i.e. N6, v14 §14/§9.5,
    // is fixed). CreateQuoteRequest genuinely has no QuoteNumber field,
    // which is CONSISTENT with that claim — but confirming a DTO shape is
    // not the same as confirming the server-side generation logic is
    // actually correct/atomic. Treat N6 as "shape-consistent with fixed,"
    // not "independently proven fixed," unless verified against the real
    // CreateQuoteCommand handler directly.
    //
    // Also note: the real ApiClient.cs has several more Sales methods
    // (GetPriceBooksForProductAsync, GetPriceRulesForProductAsync,
    // GetProductAuditEntriesAsync, SetQuotePriceBookAsync) that no tool in
    // this project currently calls — not added here since nothing asked
    // for them; flagging their existence only so a future session doesn't
    // assume the Sales surface above is exhaustive.
    // =========================================================================

    public async Task<IReadOnlyList<ProductSummaryDto>?> ListProductsAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid businessUnitId,
        string? statusFilter = null, CancellationToken ct = default)
    {
        // Confirmed against the real ApiClient.cs: the query parameter name
        // is "status", not "statusFilter" — the C# parameter name differs
        // from the wire name here. Was silently wrong before this check.
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()),
            ("status", statusFilter));
        return await GetAsync<IReadOnlyList<ProductSummaryDto>>(bearerToken, tenantSlug, $"/api/sales/products{qs}", ct);
    }

    public async Task<IReadOnlyList<PriceBookEntryDto>?> GetPriceBookEntriesAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid priceBookId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return await GetAsync<IReadOnlyList<PriceBookEntryDto>>(
            bearerToken, tenantSlug, $"/api/sales/price-books/{priceBookId}/entries{qs}", ct);
    }

    public Task<QuoteDetailDto?> GetQuoteDetailAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid quoteId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<QuoteDetailDto>(bearerToken, tenantSlug, $"/api/sales/quotes/{quoteId}{qs}", ct);
    }

    public Task<Guid> CreateQuoteAsync(
        string bearerToken, string tenantSlug, CreateQuoteRequest request, CancellationToken ct = default) =>
        PostAsync<CreateQuoteRequest, Guid>(bearerToken, tenantSlug, "/api/sales/quotes", request, ct);

    // Confirmed against real ApiClient.cs.SetQuotePriceBookAsync — route
    // PUT /api/sales/quotes/{quoteId}/price-book, void-returning.
    public Task SetQuotePriceBookAsync(
        string bearerToken, string tenantSlug, Guid quoteId, SetQuotePriceBookRequest request, CancellationToken ct = default) =>
        PutAsync(bearerToken, tenantSlug, $"/api/sales/quotes/{quoteId}/price-book", request, ct);

    public Task AddQuoteLineAsync(
        string bearerToken, string tenantSlug, Guid quoteId, AddQuoteLineRequest request, CancellationToken ct = default) =>
        PostAsync(bearerToken, tenantSlug, $"/api/sales/quotes/{quoteId}/lines", request, ct);

    // Confirmed against real ApiClient.cs.ListPriceBooksAsync — route,
    // query params (tenantId + businessUnitId), and response shape all
    // match exactly.
    public async Task<IReadOnlyList<PriceBookSummaryDto>?> ListPriceBooksAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return await GetAsync<IReadOnlyList<PriceBookSummaryDto>>(bearerToken, tenantSlug, $"/api/sales/price-books{qs}", ct);
    }

    // Confirmed against real ApiClient.cs.GetProductDetailAsync — route and
    // query params match exactly.
    public Task<ProductDetailDto?> GetProductDetailAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid productId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<ProductDetailDto>(bearerToken, tenantSlug, $"/api/sales/products/{productId}{qs}", ct);
    }

    // =========================================================================
    // CAMPAIGN — Email Templates
    // Routes/shapes confirmed against the actual CampaignEndpoints.cs/ApiClient.cs
    // uploaded this session. Base route is /api/campaigns (CampaignEndpoints.cs's
    // own MapGroup), NOT /api/crm — do not assume the CRM prefix here.
    // =========================================================================

    public async Task<IReadOnlyList<EmailTemplateDto>?> ListEmailTemplatesAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return await GetAsync<IReadOnlyList<EmailTemplateDto>>(bearerToken, tenantSlug, $"/api/campaigns/templates{qs}", ct);
    }

    public Task<EmailTemplateDetailDto?> GetEmailTemplateAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid templateId, CancellationToken ct = default) =>
        GetAsync<EmailTemplateDetailDto>(bearerToken, tenantSlug, $"/api/campaigns/templates/{templateId}?tenantId={tenantId}", ct);

    public Task<Guid> CreateEmailTemplateAsync(
        string bearerToken, string tenantSlug, CreateEmailTemplateRequest request, CancellationToken ct = default) =>
        PostAsync<CreateEmailTemplateRequest, Guid>(bearerToken, tenantSlug, "/api/campaigns/templates", request, ct);

    // Confirmed against CampaignEndpoints.cs: archive/unarchive both take
    // only { TenantId, BusinessUnitId } in the body (SimpleApiRequest server-
    // side) — no Name/Subject/etc. Mirrored here as EmailTemplateActionRequest
    // to avoid a name collision with any other Simple*Request shape in this file.
    public Task ArchiveEmailTemplateAsync(
        string bearerToken, string tenantSlug, Guid templateId, EmailTemplateActionRequest request, CancellationToken ct = default) =>
        PutAsync(bearerToken, tenantSlug, $"/api/campaigns/templates/{templateId}/archive", request, ct);

    public Task UnarchiveEmailTemplateAsync(
        string bearerToken, string tenantSlug, Guid templateId, EmailTemplateActionRequest request, CancellationToken ct = default) =>
        PutAsync(bearerToken, tenantSlug, $"/api/campaigns/templates/{templateId}/unarchive", request, ct);

    public Task<IReadOnlyList<CampaignSegmentDto>?> ListSegmentsAsync(
    string bearerToken, string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default) =>
    GetAsync<IReadOnlyList<CampaignSegmentDto>>(bearerToken, tenantSlug,
        $"/api/campaigns/segments?tenantId={tenantId}&businessUnitId={businessUnitId}", ct);

    public Task<IReadOnlyList<SingleSendCampaignDto>?> ListSingleSendCampaignsAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<SingleSendCampaignDto>>(bearerToken, tenantSlug,
            $"/api/campaigns/single-send?tenantId={tenantId}&businessUnitId={businessUnitId}", ct);

    public Task<SingleSendCampaignDetailDto?> GetSingleSendCampaignAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid businessUnitId, Guid campaignId, CancellationToken ct = default) =>
        GetAsync<SingleSendCampaignDetailDto>(bearerToken, tenantSlug,
            $"/api/campaigns/single-send/{campaignId}?tenantId={tenantId}&businessUnitId={businessUnitId}", ct);

    public Task<CampaignSendStatusDto?> GetSendStatusAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid campaignId, CancellationToken ct = default) =>
        GetAsync<CampaignSendStatusDto>(bearerToken, tenantSlug,
            $"/api/campaigns/single-send/{campaignId}/send-status?tenantId={tenantId}", ct);

    public Task<IReadOnlyList<WorkflowCampaignDto>?> ListWorkflowCampaignsAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid businessUnitId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<WorkflowCampaignDto>>(bearerToken, tenantSlug,
            $"/api/campaigns/workflows?tenantId={tenantId}&businessUnitId={businessUnitId}", ct);

    public Task<WorkflowCampaignDetailDto?> GetWorkflowCampaignAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid campaignId, CancellationToken ct = default) =>
        GetAsync<WorkflowCampaignDetailDto>(bearerToken, tenantSlug,
            $"/api/campaigns/workflow/{campaignId}?tenantId={tenantId}", ct);

    public async Task<Guid> AttachStagedOpportunityAttachmentAsync(
        string bearerToken, string tenantSlug, Guid opportunityId, Guid tenantId, Guid businessUnitId,
        string stage, Guid attachmentUploadId, Guid uploadedByUserId, string? description, CancellationToken ct)
    {
        var body = new
        {
            tenantId,
            businessUnitId,
            stage,
            attachmentUploadId,
            uploadedByUserId,
            description
        };
        return await PostAsync<object, Guid>(
            bearerToken, tenantSlug,
            $"/api/crm/opportunities/{opportunityId}/attachments/from-staging", body, ct);
    }

    public Task<IReadOnlyList<DuplicateLeadCandidateDto>?> FindDuplicateLeadCandidatesAsync(
        string bearerToken, string tenantSlug, Guid tenantId, Guid businessUnitId,
        Guid? leadId, string? email, string? phone, string? company, string? firstName, string? lastName,
        CancellationToken ct)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("businessUnitId", businessUnitId.ToString()),
            ("leadId", leadId?.ToString()),
            ("email", email),
            ("phone", phone),
            ("company", company),
            ("firstName", firstName),
            ("lastName", lastName));
        return GetAsync<IReadOnlyList<DuplicateLeadCandidateDto>>(
            bearerToken, tenantSlug, $"/api/crm/leads/duplicate-candidates{qs}", ct);
    }

}

public sealed record DuplicateLeadCandidateDto(
    Guid LeadId, string Status, string? FirstName, string? LastName,
    string? Email, string? Phone, string? Company, IReadOnlyList<string> MatchReasons);

public sealed record CampaignSegmentDto(
    Guid Id, string Name, string Description, string SourceType,
    string ExternalReferenceId, bool IsArchived, DateTimeOffset CreatedAt);

public sealed record SingleSendCampaignDto(
    Guid Id, string Name, string Status, bool IsAbTest, Guid SegmentId,
    DateTimeOffset? ScheduledAt, string? WinningLabel, DateTimeOffset CreatedAt);

public sealed record SingleSendCampaignDetailDto(
    Guid Id,
    string Name,
    string Status,
    bool IsAbTest,
    Guid SegmentId,
    string? SegmentName,
    DateTime? ScheduledAt,
    DateTime CreatedAt,
    string VariantATemplateId,
    string VariantALabel,
    decimal VariantASplitRatio,
    string? VariantBTemplateId,
    string? VariantBLabel,
    decimal? VariantBSplitRatio);

public sealed record CampaignSendStatusDto(int Total, int Queued, int Sent, int Failed);

public sealed record WorkflowCampaignDto(
    Guid Id, string Name, string Description, string Status,
    Guid SegmentId, int StepCount, DateTimeOffset CreatedAt);

public sealed record WorkflowStepDto(Guid StepId, int Order, string Label, string ActionType);

public sealed record StepTransitionDto(Guid TransitionId, Guid FromStepId, Guid ToStepId, string ConditionType);

public sealed record WorkflowCampaignDetailDto(
    Guid Id, string Name, string? Description, string Status,
    int StepCount, DateTimeOffset CreatedAt,
    IReadOnlyList<WorkflowStepDto> Steps,
    IReadOnlyList<StepTransitionDto> Transitions);


/// <summary>
/// Thrown when IESEnterprise.Api returns a non-success status. Carries the
/// actual error message(s) read from the response body — e.g. a
/// CrmDomainException's text from the stage-gate check — so tool callers
/// (and, through them, the model) see the real reason a call failed instead
/// of a generic HTTP status. The MCP SDK surfaces uncaught exceptions from
/// tool methods as tool-call errors, so this propagates cleanly without any
/// tool needing its own try/catch around every call.
/// </summary>
public sealed class McpApiCallException(int statusCode, IReadOnlyList<string> errors)
    : Exception(string.Join(" ", errors))
{
    public int StatusCode { get; } = statusCode;
    public IReadOnlyList<string> Errors { get; } = errors;
}

// ---------------------------------------------------------------------
// Top-level DTOs — mirrored field-for-field from ApiClient.cs, confirmed
// against the uploaded CrmEndpoints.cs/ApiClient.cs, not guessed.
// ---------------------------------------------------------------------

public sealed record LeadSummaryDto(
    [property: JsonPropertyName("leadId")] Guid Id,
    Guid BusinessUnitId, Guid? AccountId, Guid? ContactId,
    string Description, string Source, string Status, string? DisqualificationReason,
    DateTimeOffset CreatedAt, DateTimeOffset? QualifiedAt,
    string? FirstName = null, string? LastName = null, string? Email = null, string? Phone = null,
    string? Company = null, string? JobTitle = null, string? Country = null, string? City = null,
    string Priority = "Medium", decimal? EstimatedBudget = null,
    int? ReadinessScore = null, string? PurchaseLikelihood = null);

public sealed record LeadDetailDto(
    Guid LeadId, Guid BusinessUnitId,
    string? FirstName, string? LastName, string? Email, string? Phone, string? Company, string? JobTitle,
    string? Country, string? City, string Source, string Status, string Priority,
    int? ReadinessScore, string? PurchaseLikelihood, decimal? EstimatedBudget,
    DateTimeOffset CreatedAt, DateTimeOffset? QualifiedAt,
    Guid? AccountId, string? AccountName, string? AccountType, string? AccountWebsite,
    string? AccountBillingCity, string? AccountBillingCountry,
    Guid? ContactId, string? ContactFullName, string? ContactJobTitle, string? ContactEmail, string? ContactPhone);

public sealed record OpportunitySummaryDto(
    Guid OpportunityId, string Title, string Status, DateTimeOffset? CreatedAt,
    decimal? EstimatedValue, string? Currency,
    Guid? AccountId = null, Guid? ContactId = null, DateTimeOffset? ExpectedCloseDate = null);

// Mirrored field-for-field from ApiClient.cs's AccountResponse (the one
// ListAccountsAsync/GetAccountAsync actually return) — NOT the separate,
// apparently-unused AccountSummaryDto/AccountDetailDto records that also
// exist in that file but aren't wired to any real endpoint. Confirmed
// against the uploaded ApiClient.cs, not guessed.
public sealed record AccountResponse(
    Guid AccountId, Guid BusinessUnitId, string Name, string AccountType, string Industry,
    string? Website, string? Email, string? Phone, string? BillingCity, string? BillingCountry,
    bool IsActive, DateTimeOffset CreatedAt);

// Mirrored field-for-field from ApiClient.cs's ContactPickerDto — the
// AccountName-flattened shape returned by GET /api/crm/contacts/picker,
// the same endpoint the Existing-Contact picker UI uses.
public sealed record ContactPickerDto(
    Guid ContactId, string FullName, Guid AccountId, string AccountName,
    string? Email, string? Phone, string? JobTitle);

// Mirrored field-for-field from ApiClient.cs's CreateLeadRequest.
public sealed record CreateLeadRequest(
    Guid TenantId, Guid BusinessUnitId, string Description, string Source,
    Guid? AccountId = null, Guid? ContactId = null,
    string? FirstName = null, string? LastName = null, string? Email = null, string? Phone = null,
    string? Company = null, string? JobTitle = null, string? Country = null, string? City = null,
    string Priority = "Medium", decimal? EstimatedBudget = null);

// Mirrored field-for-field from ApiClient.cs's ConvertLeadRequest. Note
// CreateAccount/CreateContact can each independently auto-create a new
// Account/Contact — CrmTools.cs's tool description surfaces this explicitly
// per the implementation plan's §4 guidance, rather than letting the model
// discover the side effect only after the fact.
public sealed record ConvertLeadRequest(
    Guid TenantId, Guid BusinessUnitId, string OpportunityTitle,
    Guid? AccountId = null, string? Currency = null,
    decimal? EstimatedValue = null, DateTimeOffset? ExpectedCloseDate = null,
    bool CreateAccount = false, string? NewAccountName = null, string? NewAccountType = "Prospect",
    bool CreateContact = false, string? ContactFirstName = null, string? ContactLastName = null,
    string? ContactEmail = null, string? ContactPhone = null);

// Mirrored field-for-field from ApiClient.cs's SetLeadQualificationDetailsRequest.
// CONFIRMED this has no UserId field — TenantId travels via query string on
// the call itself, not in this body. This command was never subject to #52.
public sealed record SetLeadQualificationDetailsRequest(
    Guid BusinessUnitId, int? ReadinessScore, string? PurchaseLikelihood, Guid? AccountId = null);

// Mirrored field-for-field from ApiClient.cs's AdvanceStageRequest.
// ChangedByUserId is optional and now an EXPLICIT tool parameter in
// CrmTools.cs (was previously auto-sourced from a decoded token claim —
// confirmed unreliable this session for this Api's encrypted token format).
public sealed record AdvanceStageRequest(
    Guid TenantId, Guid BusinessUnitId, string NewStage,
    Guid? ChangedByUserId = null, string? ChangedByUserName = null);

// Mirrored field-for-field from ApiClient.cs's AttachmentSummaryDto.
// Metadata only — FileData is never included in the list response by
// design (confirmed against CrmEndpoints.cs's own comment: "keeps the
// list fast even when many large files are attached"). Use
// DownloadOpportunityAttachmentAsync for the actual bytes.
public sealed record AttachmentSummaryDto(
    Guid AttachmentId, Guid OpportunityId, string Stage, string FileName, string FileType,
    long FileSizeBytes, string? Description, Guid UploadedByUserId, string? UploadedByUserName,
    DateTimeOffset UploadedAt);

// Not mirrored from ApiClient.cs — no equivalent exists there (the Blazor UI
// downloads via a plain <a href>, not a typed client call, per this
// session's finding). Shape built directly from the confirmed
// Results.File(FileData, ContentType, FileName) response in CrmEndpoints.cs.
public sealed record AttachmentFileResult(string FileName, string ContentType, byte[] FileData);

// ---------------------------------------------------------------------
// Sales DTOs — confirmed against the real ApiClient.cs uploaded this
// session for every type actually used by SalesTools.cs.
// ---------------------------------------------------------------------

public sealed record ProductSummaryDto(
    [property: JsonPropertyName("Id")] Guid ProductId,
    string Name, string? ProductCode, bool IsActive, string PricingMethod, Guid? ProductFamilyId,
    string LifecycleStatus = "Active", string? CategoryPath = null, bool IsBundleParent = false);

public sealed record PriceBookEntryDto(
    Guid EntryId, Guid ProductId, string ProductName, string? ProductCode,
    decimal UnitPrice, string CurrencyCode);

public sealed record QuoteLineDto(
    Guid Id, string Description, int Quantity, decimal UnitPrice, Guid? ProductId,
    string? AppliedPricingMethod, decimal? ListUnitPrice,
    Guid? ParentQuoteLineId = null, Guid? QuoteLineGroupId = null);

public sealed record QuoteDetailDto(
    Guid Id, string QuoteNumber, string Status, decimal TotalAmount, decimal CustomerTotal,
    decimal TotalDiscountPercent, Guid? AccountId, Guid? ContactId, Guid? SalesRepUserId,
    decimal? AdditionalDiscountPercent, decimal? MarkupPercent, IReadOnlyList<QuoteLineDto> Lines,
    Guid? OpportunityId = null, string? Notes = null, DateOnly? ValidUntil = null, Guid? PriceBookId = null);

public sealed record CreateQuoteRequest(
    Guid TenantId, Guid BusinessUnitId, Guid? OpportunityId, DateOnly ValidUntil,
    string? Notes = null, Guid? AccountId = null, Guid? ContactId = null,
    Guid? SalesRepUserId = null, Guid? PriceBookId = null);

// Confirmed against real ApiClient.cs — all three fields required, no
// nullability. Backs SetQuotePriceBookAsync (PUT .../quotes/{id}/price-book).
public sealed record SetQuotePriceBookRequest(Guid TenantId, Guid BusinessUnitId, Guid PriceBookId);

// Confirmed against real ApiClient.cs: PriceBookId is nullable in the wire
// contract, and ProductId comes BEFORE PriceBookId — my earlier placeholder
// had this backwards (required, wrong position) based on misreading
// SalesTools.cs's own tool-level requirement as a DTO-level one. The tool
// (SalesAddQuoteLine) still requires the caller to always supply a value —
// that's a deliberate, stricter POLICY at the tool layer, layered on top of
// a DTO that itself matches the real, more permissive Api contract.
public sealed record AddQuoteLineRequest(
    Guid TenantId, Guid BusinessUnitId, string Description, int Quantity, decimal UnitPrice,
    Guid? ProductId = null, Guid? PriceBookId = null);

// ---------------------------------------------------------------------
// Sales — Product/PriceBook detail DTOs. CONFIRMED against the real
// ApiClient.cs uploaded this session — the earlier placeholder versions
// of these 7 types (built from ENC0033 error names alone, after a bad
// overwrite deleted the originals) were wrong in multiple fields each and
// have been fully replaced, not patched. Mirrored field-for-field.
// ---------------------------------------------------------------------

public sealed record TagDto(Guid TagId, string Name);

public sealed record ProductAttributeDto(
    Guid AttributeId, string AttributeName, string AttributeType, string? AttributeValue,
    bool IsPricingDimension, bool IsRequired, int SortOrder);

public sealed record ProductCostDto(
    Guid CostId, decimal MinQuantity, decimal? MaxQuantity, decimal UnitCost, int SortOrder);

public sealed record ProductBundleComponentDto(
    Guid ComponentId, Guid ComponentProductId, string ComponentProductName,
    decimal DefaultQuantity, bool IsRequired, bool IsPriceRolledUp,
    decimal? MinQuantity, decimal? MaxQuantity, int SortOrder);

public sealed record ProductBundleDetailDto(
    Guid BundleId, string Name, string RollUpPricingBehavior,
    IReadOnlyList<ProductBundleComponentDto> Components);

public sealed record ProductDetailDto(
    Guid ProductId, string Name, string? ProductCode, bool IsActive, string PricingMethod,
    bool IsPricingMethodEditable, Guid? ProductFamilyId, string CurrencyCode, string UnitOfMeasure,
    int? WarrantyMonths, int Version, Guid CreatedByUserId, DateTimeOffset CreatedAt,
    Guid? LastModifiedByUserId, DateTimeOffset? LastModifiedAt,
    IReadOnlyList<ProductAttributeDto> Attributes, IReadOnlyList<ProductCostDto> CostTiers,
    ProductBundleDetailDto? Bundle,
    string LifecycleStatus = "Active", IReadOnlyList<TagDto>? Tags = null,
    Guid? ProductCategoryId = null, string? CategoryPath = null);

// Confirmed against real ApiClient.cs. Field names, types, and nullability
// were all wrong in the earlier placeholder — EntryCount and BusinessUnitId
// were missing entirely, EffectiveFrom/To were the wrong type (DateOnly vs
// DateTimeOffset) and wrong nullability, and there was no CurrencyCode
// field on the real type at all.
public sealed record PriceBookSummaryDto(
    Guid PriceBookId, string Name, Guid? BusinessUnitId, bool IsActive, int EntryCount,
    DateTimeOffset EffectiveFrom, DateTimeOffset? EffectiveTo = null);


public sealed record EmailTemplateDto(
    Guid Id, string Name, string Subject, bool IsArchived, DateTimeOffset CreatedAt);

public sealed record EmailTemplateDetailDto(
    Guid Id, string Name, string Subject, string HtmlBody,
    string? PlainTextFallback, bool IsArchived, DateTimeOffset CreatedAt);

public sealed record CreateEmailTemplateRequest(
    Guid TenantId, Guid BusinessUnitId, string Name, string Subject,
    string HtmlBody, string? PlainTextFallback = null);

// Mirrors ApiClient.cs's SimpleCampaignRequest — renamed here to avoid any
// future ambiguity with other simple/action request shapes in this file.
public sealed record EmailTemplateActionRequest(Guid TenantId, Guid BusinessUnitId);