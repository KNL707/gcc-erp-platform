using IESEnterprise.ActivityLog.Application.Queries;
using IESEnterprise.AiOrchestration.Application.Queries;
using IESEnterprise.Api.Endpoints;
using IESEnterprise.CampaignManagement.Application.Commands;
using IESEnterprise.CustomerRelationship.Application.Queries;
using IESEnterprise.McpServer.Services;
using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Application.Queries;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.Web.Auth;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IESEnterprise.Web.Services;

/// <summary>
/// HTTP client wrapper for all API calls from the Web Blazor app.
/// Blazor screens inject ApiClient — never IMediator directly (rule 5.18).
/// InitialiseAsync() must be called on ICurrentUserContext before any method
/// in this class is invoked from a Blazor screen (rule 5.20).
/// </summary>
public sealed class ApiClient
{
    private readonly HttpClient _http;
    private readonly TenantSlugAccessor _slugAccessor;
    private readonly BearerTokenAccessor _tokenAccessor;
    private readonly HttpClient _httpHeavy;
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public ApiClient(IHttpClientFactory factory, TenantSlugAccessor slugAccessor, BearerTokenAccessor tokenAccessor)
    {
        _http = factory.CreateClient("api");
        _httpHeavy = factory.CreateClient("api-heavy"); // <-- NEW: Resolve the heavy client
        _slugAccessor = slugAccessor;
        _tokenAccessor = tokenAccessor;
    }

    // ── AI Workflow (AG3/AG4) ────────────────────────────────────────────────
    public Task<AiWorkflowRunDto?> GetAiWorkflowRunAsync(Guid tenantId, Guid runId, CancellationToken ct = default) =>
        GetAsync<AiWorkflowRunDto>($"/api/ai/workflows/{runId}?tenantId={tenantId}&tenantSlug={Uri.EscapeDataString(_slugAccessor.Slug ?? "")}", ct);

    public Task<Guid> CreateAiWorkflowDraftAsync(CreateAiWorkflowDraftRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateAiWorkflowDraftRequest, Guid>("/api/ai/workflows", request, ct);

    public Task ApproveAiWorkflowRunAsync(Guid tenantId, string tenantSlug, Guid businessUnitId, Guid runId, Guid approvedByUserId, IReadOnlyList<string> approvedByUserRoles, CancellationToken ct = default) =>
        PostAsync($"/api/ai/workflows/{runId}/approve",
            new ApproveAiWorkflowRunRequest(tenantId, tenantSlug, businessUnitId, approvedByUserId, approvedByUserRoles), ct);

    public Task RejectAiWorkflowRunAsync(Guid tenantId, string tenantSlug, Guid businessUnitId, Guid runId, string reason, CancellationToken ct = default) =>
        PostAsync($"/api/ai/workflows/{runId}/reject",
            new RejectAiWorkflowRunRequest(tenantId, tenantSlug, businessUnitId, reason), ct);
    public Task<IReadOnlyList<AiWorkflowRunSummaryDto>?> ListMyAiWorkflowRunsAsync(Guid tenantId, string tenantSlug, Guid userId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<AiWorkflowRunSummaryDto>>($"/api/ai/workflows?tenantId={tenantId}&tenantSlug={Uri.EscapeDataString(tenantSlug)}&requestedByUserId={userId}", ct);

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void AddTenantHeader(HttpRequestMessage request)
    {
        var slug = _slugAccessor.Slug;
        if (!string.IsNullOrWhiteSpace(slug))
            request.Headers.TryAddWithoutValidation("X-Tenant-Slug", slug);

        var token = _tokenAccessor.Token;
        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
    }

    // Replaces the bare response.EnsureSuccessStatusCode() used to be called
    // everywhere in this file. That method's own exception message is just
    // "Response status code does not indicate success: 400 (Bad Request)."
    // — it never reads the response body, so the Api's global exception
    // handler (Program.cs's app.UseExceptionHandler(...)) already returns a
    // clean { title, status, detail } JSON body on every *DomainException
    // (e.g. "Cannot mark as Closed Won: at least one document tagged
    // 'Negotiation' must be uploaded..."), but every Razor page's catch
    // block was only ever able to show the generic HTTP status text instead
    // of that real message. This reads `detail` when present and throws
    // with THAT as the exception's own Message, so every existing
    // `catch (Exception ex) { Notifications.Notify(..., ex.Message); }`
    // pattern already used throughout this codebase picks up the real
    // message with zero changes needed on the Razor side.
    private static async Task EnsureSuccessOrThrowAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;

        string? detail = null;
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<ApiProblemDetail>(cancellationToken: ct);
            detail = problem?.Detail;
        }
        catch
        { /* body wasn't the expected problem+json shape (e.g. a raw 401/404 with
                   no body) — fall through to the generic status-based message below */
        }

        throw new InvalidOperationException(
            !string.IsNullOrWhiteSpace(detail)
                ? detail
                : $"Request failed ({(int)response.StatusCode} {response.ReasonPhrase}).");
    }

    // Matches Program.cs's UseExceptionHandler shape exactly:
    // new { title = "...", status = 400, detail = ex.Message }
    // Only Detail is actually needed here — Title/Status aren't currently
    // surfaced anywhere in the UI, so they're omitted rather than modeled
    // and left unused.
    private sealed record ApiProblemDetail([property: JsonPropertyName("detail")] string? Detail);

    private async Task<T?> GetAsync<T>(string url, CancellationToken ct = default) where T : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);

        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;

        await EnsureSuccessOrThrowAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(_json, ct);
    }

    private async Task<TResult> PostStructAsync<TCommand, TResult>(
        string url, TCommand command, CancellationToken ct = default)
        where TResult : struct
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(command, options: _json)
        };
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<TResult>(_json, ct);
    }
    private async Task<TResult?> PostAsync<TCommand, TResult>(
    string url, TCommand command, CancellationToken ct = default)
    where TResult : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(command, options: _json)
        };
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<TResult>(_json, ct);
    }

    // Session 6 — class-returning counterpart to PostStructAsync. Needed for
    // response shapes carrying more than a bare Guid/bool (e.g. CreateUser's
    // new MaxUsers soft-warn flag alongside the created UserId).
    private async Task<TResult?> PostClassAsync<TCommand, TResult>(
        string url, TCommand command, CancellationToken ct = default)
        where TResult : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(command, options: _json)
        };
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<TResult>(_json, ct);
    }

    private async Task PostAsync<TCommand>(
        string url, TCommand command, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(command, options: _json)
        };
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
    }

    private async Task PutAsync<TCommand>(
        string url, TCommand command, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, url)
        {
            Content = JsonContent.Create(command, options: _json)
        };
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
    }
    private async Task<TResult> PutStructAsync<TCommand, TResult>(
       string url, TCommand command, CancellationToken ct = default)
       where TResult : struct
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, url)
        {
            Content = JsonContent.Create(command, options: _json)
        };
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<TResult>(_json, ct);
    }

    // Class-returning counterpart to PutStructAsync — same rationale as
    // PostClassAsync above (response shapes carrying more than a bare
    // Guid/bool). Added for BundleComponentMutationResult, which carries a
    // RecalculatedPriceBookEntryCount alongside the mutated ComponentId.
    private async Task<TResult?> PutClassAsync<TCommand, TResult>(
       string url, TCommand command, CancellationToken ct = default)
       where TResult : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, url)
        {
            Content = JsonContent.Create(command, options: _json)
        };
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<TResult>(_json, ct);
    }
    private async Task DeleteAsync(string url, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, url);
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
    }

    // =========================================================================
    // PLATFORM — Tenant provisioning (OpsPortal use only)
    // =========================================================================

    public Task<IReadOnlyList<TenantSummaryDto>?> ListTenantsAsync(
        string? search = null, string? status = null, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("search", search), ("status", status));
        return GetAsync<IReadOnlyList<TenantSummaryDto>>($"/api/tenants{qs}", ct);
    }

    public Task<TenantDetailDto?> GetTenantAsync(Guid id, CancellationToken ct = default) =>
        GetAsync<TenantDetailDto>($"/api/tenants/{id}", ct);

    public Task<Guid> CreateTenantAsync(CreateTenantRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateTenantRequest, Guid>("/api/tenants", request, ct);

    public Task SuspendTenantAsync(Guid id, CancellationToken ct = default) =>
        PutAsync($"/api/tenants/{id}/suspend", new { }, ct);

    public Task ReactivateTenantAsync(Guid id, CancellationToken ct = default) =>
        PutAsync($"/api/tenants/{id}/reactivate", new { }, ct);


    // =========================================================================
    // ENTERPRISE STRUCTURE
    // =========================================================================


    // ---------- Enterprise (bootstrap resolution) ----------

    // GET /api/enterprise?tenantId=
    // Called by EnterpriseContext.GetAsync() on first screen load.
    public async Task<EnterpriseDto?> GetEnterpriseAsync(Guid tenantId)
        => await GetAsync<EnterpriseDto>($"/api/enterprise?tenantId={tenantId}");

    public Task<Guid> CreateEnterpriseAsync(CreateEnterpriseRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateEnterpriseRequest, Guid>("/api/enterprise/enterprises", request, ct);

    // ---------- Divisions  ----------

    // POST /api/enterprise/divisions/rename
    public Task RenameDivisionAsync(RenameDivisionRequest request, CancellationToken ct = default) =>
        PostAsync("/api/enterprise/divisions/rename", request, ct);

    public Task<Guid> CreateDivisionAsync(CreateDivisionRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateDivisionRequest, Guid>("/api/enterprise/divisions/create", request, ct);

    public Task ActivateDivisionAsync(ActivateDivisionRequest request, CancellationToken ct = default) =>
        PostAsync("/api/enterprise/divisions/activate", request, ct);

    public Task DeactivateDivisionAsync(DeactivateDivisionRequest request, CancellationToken ct = default) =>
        PostAsync("/api/enterprise/divisions/deactivate", request, ct);

    public Task<IReadOnlyList<DivisionDto>?> GetDivisionsByEnterpriseAsync(
        Guid enterpriseId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<DivisionDto>>($"/api/enterprise/{enterpriseId}/divisions", ct);

    // GET /api/enterprise/{enterpriseId}/divisions?tenantId=
    public async Task<List<DivisionDto>> ListDivisionsAsync(Guid tenantId, Guid enterpriseId)
        => await GetAsync<List<DivisionDto>>(
               $"/api/enterprise/{enterpriseId}/divisions?tenantId={tenantId}")
           ?? new();

    // POST /api/enterprise/divisions/create
    public async Task<Guid> CreateDivisionAsync(CreateDivisionRequest req)
        => await PostStructAsync<CreateDivisionRequest, Guid>("/api/enterprise/divisions/create", req);

    // POST /api/enterprise/divisions/activate
    public async Task PostActivateDivisionAsync(Guid tenantId, Guid divisionId)
        => await PostAsync("/api/enterprise/divisions/activate",
               new ActivateDivisionRequest(tenantId, divisionId));

    // POST /api/enterprise/divisions/deactivate
    public async Task PostDeactivateDivisionAsync(Guid tenantId, Guid divisionId)
        => await PostAsync("/api/enterprise/divisions/deactivate",
               new DeactivateDivisionRequest(tenantId, divisionId));

    // POST /api/enterprise/divisions/rename
    public async Task PostRenameDivisionAsync(Guid tenantId, Guid divisionId, string newName)
        => await PostAsync("/api/enterprise/divisions/rename",
               new RenameDivisionRequest(tenantId, divisionId, newName));



    // ── Business Units ──────────────────────────────────────────────────────
    public Task<Guid> CreateBusinessUnitAsync(CreateBusinessUnitRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateBusinessUnitRequest, Guid>("/api/enterprise/business-units/create", request, ct);

    public Task DeactivateBusinessUnitAsync(DeactivateBusinessUnitRequest request, CancellationToken ct = default) =>
        PostAsync("/api/enterprise/business-units/deactivate", request, ct);

    public Task<IReadOnlyList<BusinessUnitDto>?> GetBusinessUnitsByDivisionAsync(
        Guid divisionId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<BusinessUnitDto>>($"/api/enterprise/divisions/{divisionId}/business-units", ct);

    /// <summary>
    /// Flat list of all active BusinessUnits for a tenant across all divisions.
    /// Maps to GET /api/enterprise/business-units?tenantId=
    /// Used by role-assignment pickers where EnterpriseId is not in context.
    /// </summary>
    public Task<IReadOnlyList<BusinessUnitDto>?> ListBusinessUnitsForTenantAsync(
        Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<BusinessUnitDto>>($"/api/enterprise/business-units{qs}", ct);
    }
    // GET /api/enterprise/divisions/{divisionId}/business-units?tenantId=
    // Replaces GetBusinessUnitsByDivisionAsync(divisionId) — same reason.
    public async Task<List<BusinessUnitDto>> ListBusinessUnitsByDivisionAsync(
        Guid tenantId, Guid divisionId)
        => await GetAsync<List<BusinessUnitDto>>(
               $"/api/enterprise/divisions/{divisionId}/business-units?tenantId={tenantId}")
           ?? new();

    // POST /api/enterprise/business-units/create
    public async Task<Guid> CreateBusinessUnitAsync(CreateBusinessUnitRequest req)
        => await PostStructAsync<CreateBusinessUnitRequest, Guid>("/api/enterprise/business-units/create", req);

    // POST /api/enterprise/business-units/deactivate
    public async Task PostDeactivateBusinessUnitAsync(Guid tenantId, Guid businessUnitId)
        => await PostAsync("/api/enterprise/business-units/deactivate",
               new DeactivateBusinessUnitRequest(tenantId, businessUnitId));

    // ── Legal Entity ────────────────────────────────────────────────────────
    public Task<Guid> CreateLegalEntityAsync(CreateLegalEntityRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateLegalEntityRequest, Guid>("/api/enterprise/legal-entities/create", request, ct);

    public Task<IReadOnlyList<LegalEntityDto>?> GetLegalEntitiesByEnterpriseAsync(
        Guid enterpriseId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<LegalEntityDto>>($"/api/enterprise/{enterpriseId}/legal-entities", ct);

    /// <summary>
    /// Flat list of all active LegalEntities for a tenant across all enterprises.
    /// Maps to GET /api/enterprise/legal-entities?tenantId=
    /// Used by DataAccessPolicy LE pickers where EnterpriseId is not in context.
    /// </summary>
    public Task<IReadOnlyList<LegalEntityDto>?> ListLegalEntitiesByTenantAsync(
        Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<LegalEntityDto>>($"/api/enterprise/legal-entities{qs}", ct);
    }
    // ---------- Legal Entities ----------

    // GET /api/enterprise/{enterpriseId}/legal-entities?tenantId=
    public async Task<List<LegalEntityDto>> ListLegalEntitiesAsync(Guid tenantId, Guid enterpriseId)
        => await GetAsync<List<LegalEntityDto>>(
               $"/api/enterprise/{enterpriseId}/legal-entities?tenantId={tenantId}")
           ?? new();

    // POST /api/enterprise/legal-entities/create
    public async Task<Guid> CreateLegalEntityAsync(CreateLegalEntityRequest req)
        => await PostStructAsync<CreateLegalEntityRequest, Guid>("/api/enterprise/legal-entities/create", req);

    // ── Legal Reporting Unit ────────────────────────────────────────────────
    public Task<Guid> CreateLegalReportingUnitAsync(CreateLegalReportingUnitRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateLegalReportingUnitRequest, Guid>("/api/enterprise/legal-reporting-units/create", request, ct);

    public Task<IReadOnlyList<LegalReportingUnitDto>?> GetLegalReportingUnitsByLegalEntityAsync(
        Guid legalEntityId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<LegalReportingUnitDto>>($"/api/enterprise/legal-entities/{legalEntityId}/reporting-units", ct);

    // ── Department ─────────────────────────────────────────────────────────
    public Task<Guid> CreateDepartmentAsync(CreateDepartmentRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateDepartmentRequest, Guid>("/api/enterprise/departments/create", request, ct);

    public Task AssignDepartmentAsync(AssignDepartmentToBusinessUnitRequest request, CancellationToken ct = default) =>
        PostAsync("/api/enterprise/departments/assign-business-unit", request, ct);

    public Task<IReadOnlyList<DepartmentDto>?> GetDepartmentsByEnterpriseAsync(
        Guid enterpriseId, string? scopeTypeFilter = null, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("scopeType", scopeTypeFilter));
        return GetAsync<IReadOnlyList<DepartmentDto>>($"/api/enterprise/{enterpriseId}/departments{qs}", ct);
    }


    // ---------- Legal Reporting Units ----------

    // GET /api/enterprise/legal-entities/{legalEntityId}/reporting-units?tenantId=
    public async Task<List<LegalReportingUnitDto>> ListLegalReportingUnitsAsync(Guid tenantId, Guid legalEntityId)
        => await GetAsync<List<LegalReportingUnitDto>>(
               $"/api/enterprise/legal-entities/{legalEntityId}/reporting-units?tenantId={tenantId}")
           ?? new();

    // POST /api/enterprise/legal-reporting-units/create
    public async Task<Guid> CreateLegalReportingUnitAsync(CreateLruRequest req)
        => await PostStructAsync<CreateLruRequest, Guid>("/api/enterprise/legal-reporting-units/create", req);

    // ---------- Departments ----------

    // GET /api/enterprise/{enterpriseId}/departments?tenantId=&scopeType=
    public async Task<List<DepartmentDto>> ListDepartmentsAsync(
        Guid tenantId, Guid enterpriseId, string? scopeType = null)
    {
        var url = $"/api/enterprise/{enterpriseId}/departments?tenantId={tenantId}";
        if (!string.IsNullOrEmpty(scopeType)) url += $"&scopeType={scopeType}";
        return await GetAsync<List<DepartmentDto>>(url) ?? new();
    }

    // POST /api/enterprise/departments/create
    public async Task<Guid> CreateDepartmentAsync(CreateDepartmentRequest req)
        => await PostStructAsync<CreateDepartmentRequest, Guid>("/api/enterprise/departments/create", req);

    // POST /api/enterprise/departments/assign-business-unit
    public async Task PostAssignDepartmentAsync(AssignDepartmentToBusinessUnitRequest req)
        => await PostAsync("/api/enterprise/departments/assign-business-unit", req);
    public Task DeactivateDepartmentAsync(DeactivateDepartmentRequest req, CancellationToken ct = default)
    => PostAsync("/api/enterprise/departments/deactivate", req, ct);

    // =========================================================================
    // ENTERPRISE — Document Numbering
    // =========================================================================

    public Task<GenerateDocumentNumberResponse?> GenerateDocumentNumberAsync(
        Guid tenantId, Guid businessUnitId, string documentType, CancellationToken ct = default) =>
        PostAsync<GenerateDocumentNumberRequest, GenerateDocumentNumberResponse>(
            "/api/enterprise/document-numbers/generate",
            new GenerateDocumentNumberRequest(tenantId, businessUnitId, documentType), ct);

    public Task<DocumentNumberingConfigDto?> GetDocumentNumberingConfigAsync(
        Guid tenantId, string documentType, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()), ("documentType", documentType));
        return GetAsync<DocumentNumberingConfigDto>($"/api/enterprise/document-numbering-config{qs}", ct);
    }

    public Task<Guid> SaveDocumentNumberingConfigAsync(
        SaveDocumentNumberingConfigRequest request, CancellationToken ct = default) =>
        PostStructAsync<SaveDocumentNumberingConfigRequest, Guid>(
            "/api/enterprise/document-numbering-config", request, ct);


    // =========================================================================
    // FINANCIAL LEDGER
    // =========================================================================

    public Task<Guid> InitialiseLedgerAsync(InitialiseLedgerRequest request, CancellationToken ct = default) =>
        PostStructAsync<InitialiseLedgerRequest, Guid>("/api/ledger/ledgers", request, ct);

    public Task<Guid> AddAccountSegmentAsync(AddAccountSegmentRequest request, CancellationToken ct = default) =>
        PostStructAsync<AddAccountSegmentRequest, Guid>("/api/ledger/account-segments", request, ct);

    public Task OpenLedgerAsync(OpenLedgerRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/ledger/ledgers/{request.LedgerId}/open", request, ct);

    public Task<LedgerOverviewDto?> GetLedgerOverviewAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default) =>
        GetAsync<LedgerOverviewDto>($"/api/ledger/ledgers?tenantId={tenantId}&businessUnitId={businessUnitId}", ct);

    public Task<IReadOnlyList<AccountSegmentDto>?> ListAccountSegmentsAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<AccountSegmentDto>>($"/api/ledger/account-segments?tenantId={tenantId}&businessUnitId={businessUnitId}", ct);

    // =========================================================================
    // CRM — Accounts
    // =========================================================================

    public Task<IReadOnlyList<AccountResponse>?> ListAccountsAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<AccountResponse>>($"/api/crm/accounts{qs}", ct);
    }

    public Task<AccountResponse?> GetAccountAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<AccountResponse>($"/api/crm/accounts/{id}{qs}", ct);
    }

    public Task<Guid> CreateAccountAsync(CreateAccountApiRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateAccountApiRequest, Guid>("/api/crm/accounts", request, ct);

    public Task UpdateAccountAsync(Guid tenantId, Guid businessUnitId, Guid id,
        UpdateAccountApiRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/accounts/{id}",
            new UpdateAccountApiRequest(tenantId, businessUnitId, request.Name, request.Industry,
                request.Website, request.BillingCity, request.BillingCountry), ct);
    public Task UpdateLeadDetailsAsync(Guid tenantId, Guid businessUnitId, Guid id,
    UpdateLeadDetailsApiRequest request, CancellationToken ct = default) =>
    PutAsync($"/api/crm/leads/{id}",
        new UpdateLeadDetailsApiRequest(tenantId, businessUnitId, request.FirstName,
            request.LastName, request.Email, request.Phone, request.Company,
            request.JobTitle, request.EstimatedBudget), ct);

    public Task DeactivateAccountAsync(Guid tenantId, Guid businessUnitId, Guid id,
        CancellationToken ct = default) =>
        PutAsync($"/api/crm/accounts/{id}/deactivate",
            new DeactivateAccountApiRequest(tenantId, businessUnitId), ct);

    public async Task<BulkImportResultDto?> BulkImportAccountsAsync(
        byte[] fileBytes, string fileName, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        using var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(fileBytes);
        content.Add(fileContent, "file", fileName);
        content.Add(new StringContent(tenantId.ToString()), "tenantId");
        content.Add(new StringContent(businessUnitId.ToString()), "businessUnitId");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/crm/accounts/bulk-import")
        {
            Content = content
        };
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<BulkImportResultDto>(_json, ct);
    }

    public async Task<string> DownloadAccountImportTemplateAsync(CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/crm/accounts/bulk-import/template");
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        return await response.Content.ReadAsStringAsync(ct);
    }

    public async Task<LeadScoreSuggestionDto?> GetLeadScoreSuggestionAsync(
    Guid tenantId, Guid leadId, CancellationToken ct = default) =>
    await GetAsync<LeadScoreSuggestionDto>($"/api/crm/leads/{leadId}/score-suggestion?tenantId={tenantId}", ct);

    // =========================================================================
    // CRM — Contacts
    // =========================================================================

    public Task<IReadOnlyList<ContactResponse>?> ListContactsByAccountAsync(
        Guid tenantId, Guid accountId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<ContactResponse>>($"/api/crm/accounts/{accountId}/contacts{qs}", ct);
    }

    public Task<ContactResponse?> GetContactAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<ContactResponse>($"/api/crm/contacts/{id}{qs}", ct);
    }

    public Task<Guid> CreateContactAsync(Guid tenantId, Guid businessUnitId, Guid accountId,
        CreateContactApiRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateContactApiRequest, Guid>(
            $"/api/crm/accounts/{accountId}/contacts",
            new CreateContactApiRequest(
                TenantId: tenantId, BusinessUnitId: businessUnitId,
                FirstName: request.FirstName, LastName: request.LastName,
                JobTitle: request.JobTitle, Email: request.Email, Phone: request.Phone,
                IsPrimary: request.IsPrimary,
                WhatsAppNumber: request.WhatsAppNumber, WhatsAppOptIn: request.WhatsAppOptIn), ct);


    public Task UpdateContactAsync(Guid tenantId, Guid businessUnitId, Guid id,
        UpdateContactApiRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/contacts/{id}",
            new UpdateContactApiRequest(
                TenantId: tenantId, BusinessUnitId: businessUnitId,
                FirstName: request.FirstName, LastName: request.LastName,
                JobTitle: request.JobTitle, Email: request.Email, Phone: request.Phone,
                WhatsAppNumber: request.WhatsAppNumber, WhatsAppOptIn: request.WhatsAppOptIn), ct);

    public Task<IReadOnlyList<ContactSummaryDto>?> ListContactsAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<ContactSummaryDto>>($"/api/crm/contacts{qs}", ct);
    }

    // =========================================================================
    // CRM — Leads
    // =========================================================================
    public Task<IReadOnlyList<LeadSummaryDto>?> ListLeadsAsync(
       Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<LeadSummaryDto>>($"/api/crm/leads{qs}", ct);
    }

    public Task<Guid> CreateLeadAsync(CreateLeadRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateLeadRequest, Guid>("/api/crm/leads", request, ct);

    public Task QualifyLeadAsync(Guid id, QualifyLeadRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/leads/{id}/qualify", request, ct);

    public Task DisqualifyLeadAsync(Guid id, DisqualifyLeadRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/leads/{id}/disqualify", request, ct);

    public Task<Guid> ConvertLeadAsync(Guid id, ConvertLeadRequest request, CancellationToken ct = default) =>
        PutStructAsync<ConvertLeadRequest, Guid>($"/api/crm/leads/{id}/convert", request, ct);

    // Session 6 — flattened lead detail (account + contact joined server-side)
    public Task<LeadDetailDto?> GetLeadDetailAsync(Guid tenantId, Guid leadId, CancellationToken ct = default) =>
        GetAsync<LeadDetailDto>($"/api/crm/leads/{leadId}/detail?tenantId={tenantId}", ct);

    // Session 6 — qualification assessment (ReadinessScore + PurchaseLikelihood)
    public Task SetLeadQualificationDetailsAsync(Guid tenantId, Guid id, SetLeadQualificationDetailsRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/leads/{id}/qualification?tenantId={tenantId}", request, ct);

    // Session 6 — contact picker (active contacts + AccountName, server-side join)
    public Task<IReadOnlyList<ContactPickerDto>?> ListContactsForPickerAsync(Guid tenantId, Guid businessUnitId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ContactPickerDto>>($"/api/crm/contacts/picker?tenantId={tenantId}&businessUnitId={businessUnitId}", ct);


    // =========================================================================
    // CRM — Opportunities
    // =========================================================================
    public Task<IReadOnlyList<OpportunitySummaryDto>?> ListOpportunitiesAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<OpportunitySummaryDto>>($"/api/crm/opportunities{qs}", ct);
    }

    public Task<Guid> CreateOpportunityAsync(
    CreateOpportunityRequest request, CancellationToken ct = default) =>
    PostStructAsync<CreateOpportunityRequest, Guid>("/api/crm/opportunities", request, ct);

    public Task AdvanceOpportunityStageAsync(Guid opportunityId, AdvanceStageRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/opportunities/{opportunityId}/advance-stage", request, ct);

    public Task MarkOpportunityWonAsync(Guid opportunityId, MarkWonRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/opportunities/{opportunityId}/mark-won", request, ct);

    public Task MarkOpportunityLostAsync(Guid opportunityId, MarkLostRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/opportunities/{opportunityId}/mark-lost", request, ct);

    // ── Opportunity Stage Attachments (Session 5) ────────────────────────────

    /// <summary>
    /// Lists attachment metadata for an opportunity. No FileData bytes returned.
    /// Optional stage filter — omit to get all stages.
    /// Signature: (tenantId, opportunityId, stage?) — tenantId first to match
    /// all other CRM query methods in this file.
    /// </summary>
    public Task<IReadOnlyList<AttachmentSummaryDto>?> ListOpportunityAttachmentsAsync(
        Guid tenantId,
        Guid opportunityId,
        string? stage = null,
        CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("stage", stage));
        return GetAsync<IReadOnlyList<AttachmentSummaryDto>>(
            $"/api/crm/opportunities/{opportunityId}/attachments{qs}", ct);
    }

    /// <summary>
    /// Uploads a file as a stage document for an Opportunity.
    /// Uses multipart/form-data via HttpRequestMessage — same pattern as
    /// BulkImportAccountsAsync, which is the confirmed working approach for
    /// multipart in this Minimal API setup.
    /// Returns the new AttachmentId (Guid).
    /// </summary>
    public async Task<Guid> UploadOpportunityAttachmentAsync(
        Guid opportunityId,
        Guid tenantId,
        Guid businessUnitId,
        string stage,
        string fileName,
        byte[] fileData,
        Guid uploadedByUserId,
        string? uploadedByUserName = null,
        string? description = null,
        CancellationToken ct = default)
    {
        using var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(fileData);
        content.Add(fileContent, "file", fileName);
        content.Add(new StringContent(tenantId.ToString()), "tenantId");
        content.Add(new StringContent(businessUnitId.ToString()), "businessUnitId");
        content.Add(new StringContent(uploadedByUserId.ToString()), "uploadedByUserId");
        if (!string.IsNullOrWhiteSpace(uploadedByUserName))
            content.Add(new StringContent(uploadedByUserName.Trim()), "uploadedByUserName");

        content.Add(new StringContent(stage), "stage");
        if (!string.IsNullOrWhiteSpace(description))
            content.Add(new StringContent(description.Trim()), "description");

        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"/api/crm/opportunities/{opportunityId}/attachments")
        {
            Content = content
        };
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        await EnsureSuccessOrThrowAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<Guid>(_json, ct);
    }

    /// <summary>
    /// Soft-deletes an attachment.
    /// </summary>
    public Task DeleteOpportunityAttachmentAsync(
        Guid tenantId, Guid businessUnitId, Guid attachmentId, Guid requestingUserId,
        CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("businessUnitId", businessUnitId.ToString()),
            ("requestingUserId", requestingUserId.ToString()));
        return DeleteAsync(
            $"/api/crm/opportunities/attachments/{attachmentId}{qs}", ct);
    }

    /// <summary>
    /// Builds a direct download URL. AllowAnonymous (Phase 1 rule 5.23) means
    /// a plain &lt;a href&gt; works without a bearer token in the browser.
    /// </summary>
    public string GetAttachmentDownloadUrl(Guid attachmentId, Guid tenantId) =>
        $"{_http.BaseAddress?.ToString().TrimEnd('/')}" +
        $"/api/crm/opportunities/attachments/{attachmentId}/download" +
        $"?tenantId={tenantId}";

    /// <summary>
    /// Fetches a single opportunity by ID. Session 6 — powers OpportunityDetail.razor.
    /// </summary>
    public Task<OpportunityDetailDto?> GetOpportunityAsync(
        Guid tenantId, Guid opportunityId, CancellationToken ct = default) =>
        GetAsync<OpportunityDetailDto>(
            $"/api/crm/opportunities/{opportunityId}?tenantId={tenantId}", ct);

    /// <summary>
    /// Fetches the stage-transition timeline for an opportunity. Session 6.
    /// </summary>
    public Task<IReadOnlyList<OpportunityStageHistoryDto>?> GetOpportunityStageHistoryAsync(
        Guid tenantId, Guid opportunityId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<OpportunityStageHistoryDto>>(
            $"/api/crm/opportunities/{opportunityId}/history?tenantId={tenantId}", ct);
    public Task AssignOpportunityAsync(
        Guid opportunityId, AssignOpportunityRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/opportunities/{opportunityId}/assign", request, ct);

    public Task UpdateOpportunityValueAsync(
        Guid opportunityId,
        UpdateOpportunityValueRequest request,
        CancellationToken ct = default) =>
        PutAsync($"/api/crm/opportunities/{opportunityId}/value", request, ct);


    public Task<IReadOnlyList<StageProbabilityDto>?> ListStageProbabilitiesAsync(
    Guid tenantId, Guid? businessUnitId = null, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("businessUnitId", businessUnitId?.ToString()));
        return GetAsync<IReadOnlyList<StageProbabilityDto>>(
            $"/api/sales/stage-probabilities{qs}", ct);
    }

    public Task SetStageProbabilityAsync(
    SetStageProbabilityRequest request, CancellationToken ct = default) =>
    PutAsync("/api/sales/stage-probabilities", request, ct);

    public Task<RecomputeStageProbabilitiesResult?> RecomputeStageProbabilitiesAsync(
    RecomputeStageProbabilitiesRequest request, CancellationToken ct = default) =>
    PostClassAsync<RecomputeStageProbabilitiesRequest, RecomputeStageProbabilitiesResult>(
        "/api/sales/stage-probabilities/recompute", request, ct);

    // =========================================================================
    // Activity Log — My Tasks (ACT-6)
    // =========================================================================

    public Task<IReadOnlyList<ActivityDto>?> GetMyOpenTasksAsync(
        Guid tenantId, Guid businessUnitId, Guid userId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("businessUnitId", businessUnitId.ToString()),
            ("userId", userId.ToString()));
        return GetAsync<IReadOnlyList<ActivityDto>>($"/api/activities/my-tasks{qs}", ct);
    }

    public Task CompleteActivityAsync(
        Guid tenantId, Guid businessUnitId, Guid activityId, Guid completedByUserId, CancellationToken ct = default) =>
        PostAsync($"/api/activities/{activityId}/complete",
            new CompleteActivityRequest(tenantId, businessUnitId, completedByUserId), ct);

    // MULTI-NUMBER-PER-TENANT CHANGE (this session): a tenant can now have
    // a WhatsApp number configured per Business Unit, plus an optional
    // tenant-wide default used as a fallback for BUs without their own
    // number. GetWhatsAppConfigStatusAsync/SaveWhatsAppConfigAsync (single-
    // number, tenant-only) are REPLACED by the list/save/delete trio below.
    // SPEC: see WhatsAppServerSide.SPEC.md for the endpoint contract these
    // assume — the actual server-side entity/handler/endpoint were not
    // available when this client-side change was made and still need to be
    // built or reconciled against whatever already exists.

    /// <summary>
    /// Lists every configured WhatsApp number for the tenant — one entry
    /// per Business Unit that has its own dedicated number, plus a
    /// synthetic entry (BusinessUnitId = null) representing the tenant
    /// default/fallback number, if one is configured. Never returns the
    /// access token (write-only, same as the original single-number
    /// design) — IsConfigured/PhoneNumberId are the only fields the UI
    /// needs to render the list.
    /// </summary>
    public Task<IReadOnlyList<WhatsAppBusinessUnitConfigDto>?> ListWhatsAppConfigsAsync(
        Guid tenantId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<WhatsAppBusinessUnitConfigDto>>(
            $"/api/whatsapp-config?tenantId={tenantId}", ct);

    /// <summary>
    /// Saves (creates or replaces) the number configured for a specific
    /// Business Unit. Pass businessUnitId = null to save the tenant-wide
    /// default/fallback number instead of a BU-specific one — mirrors
    /// WhatsAppTenantConfigResolver's SetBusinessUnitConfigAsync vs.
    /// SetTenantDefaultConfigAsync split on the gateway side.
    /// </summary>
    public Task SaveWhatsAppConfigAsync(
    Guid tenantId, Guid? businessUnitId, string apiToken, string phoneNumberId, string? wabaId = null, CancellationToken ct = default) =>
    PostAsync("/api/whatsapp-config",
        new SaveWhatsAppConfigRequest(tenantId, businessUnitId, apiToken, phoneNumberId, wabaId), ct);

    /// <summary>
    /// nameFilter is accepted here but NOT wired into WhatsAppTemplates.razor's
    /// UI yet — search stays disabled pending the technical spike confirming
    /// whether Meta's name/name_or_content filter is exact-match or prefix
    /// (flagged repeatedly in the earlier review, never resolved). The
    /// parameter exists so the contract doesn't need to change again once that
    /// spike lands — only the UI's disabled state does.
    /// </summary>
    public Task<PagedWhatsAppTemplatesDto?> ListWhatsAppTemplatesAsync(
        Guid tenantId, string? afterCursor = null, string? nameFilter = null,
        int pageSize = 25, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("pageSize", pageSize.ToString()),
            ("afterCursor", afterCursor),
            ("nameFilter", nameFilter));
        return GetAsync<PagedWhatsAppTemplatesDto>($"/api/whatsapp/templates{qs}", ct);
    }

    public Task EnableWhatsAppInsightsAsync(
    Guid tenantId, Guid businessUnitId, CancellationToken ct = default) =>
    PostAsync<object>(
        $"/api/whatsapp-config/{tenantId}/insights/enable?businessUnitId={businessUnitId}&consentConfirmed=true",
        new { }, ct);
    public Task<WhatsAppInsightsStatusDto?> GetWhatsAppInsightsStatusAsync(
    Guid tenantId, CancellationToken ct = default) =>
    GetAsync<WhatsAppInsightsStatusDto>($"/api/whatsapp-config/insights/status?tenantId={tenantId}", ct);

    public Task<WhatsAppInsightsDto?> GetWhatsAppInsightsAsync(
        Guid tenantId, Guid? businessUnitId, string templateId, int days, CancellationToken ct = default) =>
        GetAsync<WhatsAppInsightsDto>(
            $"/api/whatsapp-config/templates/{Uri.EscapeDataString(templateId)}/analytics"
            + BuildQueryString(("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId?.ToString()),
                               ("days", days.ToString())), ct);

    /// <summary>
    /// Removes the number configured for a specific Business Unit (that BU
    /// falls back to the tenant default afterward, if one exists). Pass
    /// businessUnitId = null to remove the tenant-wide default itself.
    /// </summary>
    public Task DeleteWhatsAppConfigAsync(
        Guid tenantId, Guid? businessUnitId, CancellationToken ct = default) =>
        DeleteAsync(
            businessUnitId is null
                ? $"/api/whatsapp-config?tenantId={tenantId}"
                : $"/api/whatsapp-config?tenantId={tenantId}&businessUnitId={businessUnitId}",
            ct);

    // =========================================================================
    // WHATSAPP — Unmatched inbound message review queue
    // =========================================================================

    public Task<IReadOnlyList<UnmatchedMessageDto>?> ListPendingWhatsAppUnmatchedAsync(
        Guid tenantId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<UnmatchedMessageDto>>(
            $"/api/whatsapp/unmatched?tenantId={tenantId}", ct);

    public Task ResolveWhatsAppUnmatchedAsync(
        Guid unmatchedMessageId, ResolveUnmatchedMessageRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/whatsapp/unmatched/{unmatchedMessageId}/resolve", request, ct);

    public Task DismissWhatsAppUnmatchedAsync(
        Guid unmatchedMessageId, DismissUnmatchedMessageRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/whatsapp/unmatched/{unmatchedMessageId}/dismiss", request, ct);


    // =========================================================================
    // CRM — Duplicate Detection & Merge (Track 7)
    // =========================================================================

    public Task<IReadOnlyList<DuplicateCandidateResponse>?> FindDuplicateAccountsAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<DuplicateCandidateResponse>>($"/api/crm/duplicates/accounts{qs}", ct);
    }

    public Task<IReadOnlyList<DuplicateCandidateResponse>?> FindDuplicateContactsAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<DuplicateCandidateResponse>>($"/api/crm/duplicates/contacts{qs}", ct);
    }

    public Task MergeAccountsAsync(MergeAccountsApiRequest request, CancellationToken ct = default) =>
        PostAsync("/api/crm/accounts/merge", request, ct);

    public Task MergeContactsAsync(MergeContactsApiRequest request, CancellationToken ct = default) =>
        PostAsync("/api/crm/contacts/merge", request, ct);


    // =========================================================================
    // SALES — Pipeline & Forecast
    // =========================================================================

    public Task<IReadOnlyList<PipelineEntryDto>?> GetPipelineAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<PipelineEntryDto>>($"/api/sales/pipeline{qs}", ct);
    }

    public Task<IReadOnlyList<ForecastDto>?> GetForecastAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<ForecastDto>>($"/api/sales/forecast{qs}", ct);
    }

    public Task<EnsureForecastPeriodResponse?> EnsureForecastPeriodAsync(
    EnsureForecastPeriodRequest request, CancellationToken ct = default) =>
    PostClassAsync<EnsureForecastPeriodRequest, EnsureForecastPeriodResponse>(
        "/api/sales/forecast/periods", request, ct);

    public Task<CreateDraftSubmissionResponse?> CreateOrGetDraftSubmissionAsync(
        CreateDraftSubmissionRequest request, CancellationToken ct = default) =>
        PostClassAsync<CreateDraftSubmissionRequest, CreateDraftSubmissionResponse>(
            "/api/sales/forecast/submissions/draft", request, ct);

    public Task SubmitForecastAsync(Guid submissionId, TenantOnlyRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/sales/forecast/submissions/{submissionId}/submit", request, ct);

    public Task ReopenForecastAsync(Guid submissionId, TenantOnlyRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/sales/forecast/submissions/{submissionId}/reopen", request, ct);

    public Task SetForecastLineCategoryAsync(
        Guid submissionId, Guid opportunityId, SetForecastLineCategoryRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/forecast/submissions/{submissionId}/lines/{opportunityId}/category", request, ct);

    public Task OverrideForecastLineCategoryAsync(
        Guid submissionId, Guid opportunityId, OverrideForecastLineCategoryRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/forecast/submissions/{submissionId}/lines/{opportunityId}/override", request, ct);

    public Task<ForecastSummaryDto?> GetForecastSummaryAsync(
        Guid tenantId, Guid periodId, string groupBy = "BusinessUnit", CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("periodId", periodId.ToString()),
            ("groupBy", groupBy));
        return GetAsync<ForecastSummaryDto>($"/api/sales/forecast/summary{qs}", ct);
    }

    public Task<ForecastDetailDto?> GetForecastDetailAsync(
        Guid tenantId, Guid submissionId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<ForecastDetailDto>($"/api/sales/forecast/submissions/{submissionId}{qs}", ct);
    }

    public Task<IReadOnlyList<ForecastHistoryItemDto>?> GetForecastHistoryAsync(
        Guid tenantId, Guid periodId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("periodId", periodId.ToString()));
        return GetAsync<IReadOnlyList<ForecastHistoryItemDto>>($"/api/sales/forecast/history{qs}", ct);
    }

    public Task<IReadOnlyList<OpenPipelineLineDto>?> GetOpenPipelineForPeriodAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<OpenPipelineLineDto>>($"/api/sales/forecast/open-pipeline{qs}", ct);
    }

    // =========================================================================
    // SALES — Quotes
    // =========================================================================

    public Task<IReadOnlyList<QuoteSummaryDto>?> ListQuotesAsync(
        Guid tenantId, Guid businessUnitId, Guid? opportunityId = null, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()),
            ("opportunityId", opportunityId?.ToString()));
        return GetAsync<IReadOnlyList<QuoteSummaryDto>>($"/api/sales/quotes{qs}", ct);
    }

    public Task<Guid> CreateQuoteAsync(CreateQuoteRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateQuoteRequest, Guid>("/api/sales/quotes", request, ct);

    public Task UpdateQuoteHeaderAsync(Guid quoteId, UpdateQuoteHeaderRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/quotes/{quoteId}/header", request, ct);
    public Task SetQuotePriceBookAsync(Guid quoteId, SetQuotePriceBookRequest request, CancellationToken ct = default) =>
    PutAsync($"/api/sales/quotes/{quoteId}/price-book", request, ct);

    public Task AddQuoteLineAsync(Guid id, AddQuoteLineRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/sales/quotes/{id}/lines", request, ct);

    // ── Quote Lines ──────────────────────────────────────────────────────────────
    public Task AddQuoteLineFormResult(Guid quoteId, AddQuoteLineRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/sales/quotes/{quoteId}/lines", request, ct);
    public Task IssueQuoteAsync(Guid id, IssueQuoteRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/quotes/{id}/issue", request, ct);

    public Task ApproveQuoteAsync(Guid id, ApproveQuoteRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/quotes/{id}/approve", request, ct);


    public Task<IReadOnlyList<PendingApprovalQuoteDto>?> ListQuotesPendingApprovalAsync(
        Guid tenantId, Guid businessUnitId, string? requiredApproverRole = null,
        CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("businessUnitId", businessUnitId.ToString()),
            ("requiredApproverRole", requiredApproverRole));
        return GetAsync<IReadOnlyList<PendingApprovalQuoteDto>>($"/api/sales/quotes/pending-approval{qs}", ct);
    }


    public Task<QuoteDetailDto?> GetQuoteDetailAsync(
        Guid tenantId, Guid quoteId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<QuoteDetailDto>($"/api/sales/quotes/{quoteId}{qs}", ct);
    }

    public Task AddBundleToQuoteAsync(
        Guid quoteId, AddBundleToQuoteRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/sales/quotes/{quoteId}/bundles", request, ct);
    public Task<Guid> CloneQuoteAsync(
       Guid quoteId, CloneQuoteRequest request, CancellationToken ct = default) =>
       PostStructAsync<CloneQuoteRequest, Guid>($"/api/sales/quotes/{quoteId}/clone", request, ct);

    public Task RemoveQuoteLineAsync(Guid quoteId, Guid lineId, Guid tenantId, Guid businessUnitId, CancellationToken ct = default) =>
    DeleteAsync($"/api/sales/quotes/{quoteId}/lines/{lineId}?tenantId={tenantId}&businessUnitId={businessUnitId}", ct);

    public Task UpdateQuoteLineQuantityAsync(Guid quoteId, Guid lineId, UpdateQuoteLineQuantityRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/quotes/{quoteId}/lines/{lineId}/quantity", request, ct);


    // =========================================================================
    // SALES — Products
    // =========================================================================

    public Task<IReadOnlyList<ProductSummaryDto>?> ListProductsAsync(
        Guid tenantId, Guid businessUnitId, string? statusFilter = null, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()), ("status", statusFilter));
        return GetAsync<IReadOnlyList<ProductSummaryDto>>($"/api/sales/products{qs}", ct);
    }

    public Task<Guid> CreateProductAsync(CreateProductRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateProductRequest, Guid>("/api/sales/products", request, ct);

    public Task UpdateProductAsync(
        Guid productId, UpdateProductRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/products/{productId}", request, ct);

    public Task<Guid> CloneProductAsync(
        Guid productId, CloneProductRequest request, CancellationToken ct = default) =>
        PostStructAsync<CloneProductRequest, Guid>($"/api/sales/products/{productId}/clone", request, ct);

    public Task<ProductDetailDto?> GetProductDetailAsync(
        Guid productId, Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<ProductDetailDto>($"/api/sales/products/{productId}{qs}", ct);
    }

    public Task<Guid> CreateProductBundleAsync(
        Guid productId, CreateProductBundleRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateProductBundleRequest, Guid>(
            $"/api/sales/products/{productId}/bundle", request, ct);

    public Task<IReadOnlyList<ProductPriceBookEntryDto>?> GetPriceBooksForProductAsync(
        Guid productId, Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<ProductPriceBookEntryDto>>(
            $"/api/sales/products/{productId}/price-books{qs}", ct);
    }

    public Task<IReadOnlyList<ProductPriceRuleDto>?> GetPriceRulesForProductAsync(
        Guid productId, Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<ProductPriceRuleDto>>(
            $"/api/sales/products/{productId}/price-rules{qs}", ct);
    }

    public Task<IReadOnlyList<AuditEntrySummaryDto>?> GetProductAuditEntriesAsync(
        Guid productId, Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<AuditEntrySummaryDto>>(
            $"/api/sales/products/{productId}/audit-entries{qs}", ct);
    }

    // Session F2 — AI Call Audit Logging
    public async Task<Guid> RecordAiCallAuditAsync(
        Guid tenantId, string tenantSlug, Guid? businessUnitId,
        string sourceContext, string action, Guid actorUserId,
        string actorDisplayName, string actorEmail,
        string entityType, string entityId, string entityDescription,
        CancellationToken ct = default)
    {
        var auditDto = new
        {
            TenantId = tenantId,
            TenantSlug = tenantSlug,
            BusinessUnitId = businessUnitId,
            SourceContext = sourceContext,
            Action = action,
            ActorUserId = actorUserId,
            ActorDisplayName = actorDisplayName,
            ActorEmail = actorEmail,
            EntityType = entityType,
            EntityId = entityId,
            EntityDescription = entityDescription,
            DetailsJson = (string?)null
        };

        return await PostStructAsync<object, Guid>(
            "/api/auditlog/record-ai-call", auditDto, ct);
    }

    public Task ActivateProductAsync(
        Guid productId, ProductLifecycleRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/products/{productId}/activate", request, ct);

    public Task DeactivateProductAsync(
        Guid productId, ProductLifecycleRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/products/{productId}/deactivate", request, ct);

    // Tenant-wide product list (no BU filter) — for PriceBooks.razor's Add
    // Entry picker on tenant-wide price books. See ProductLifecycleRequest
    // note above and SalesQueries.cs's ListProductsByTenantQuery comment.
    public Task<IReadOnlyList<ProductSummaryDto>?> ListProductsByTenantAsync(
        Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<ProductSummaryDto>>($"/api/sales/products/by-tenant{qs}", ct);
    }

    public Task<IReadOnlyList<ProductFamilyDto>?> ListProductFamiliesAsync(
        Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<ProductFamilyDto>>($"/api/sales/product-families{qs}", ct);
    }

    public Task<Guid> CreateProductFamilyAsync(
        CreateProductFamilyRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateProductFamilyRequest, Guid>("/api/sales/product-families", request, ct);

    public Task<IReadOnlyList<UnitOfMeasureDto>?> ListUnitOfMeasuresAsync(Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<UnitOfMeasureDto>>($"/api/sales/units-of-measure{qs}", ct);
    }

    public Task<Guid> CreateUnitOfMeasureAsync(CreateUnitOfMeasureRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateUnitOfMeasureRequest, Guid>("/api/sales/units-of-measure", request, ct);


    // =========================================================================
    // SALES — Product Categories (NEW — hierarchical, tenant-global, mirrors
    // ProductFamily's tenant-global scoping, unlike Product itself which is
    // BusinessUnitId-scoped)
    // =========================================================================

    public Task<IReadOnlyList<ProductCategoryDto>?> ListProductCategoriesAsync(
        Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<ProductCategoryDto>>($"/api/sales/product-categories{qs}", ct);
    }

    public Task<Guid> CreateProductCategoryAsync(
        CreateProductCategoryRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateProductCategoryRequest, Guid>("/api/sales/product-categories", request, ct);

    public Task DeactivateProductCategoryAsync(
        Guid categoryId, DeactivateProductCategoryRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/product-categories/{categoryId}/deactivate", request, ct);

    // =========================================================================
    // SALES — Tags (NEW — tenant-global, many-to-many with Product via its
    // own ProductTag join aggregate, not loaded as part of ProductDetailDto's
    // Attributes/CostTiers hydration)
    // =========================================================================

    public Task<IReadOnlyList<TagDto>?> ListTagsAsync(
        Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<TagDto>>($"/api/sales/tags{qs}", ct);
    }

    public Task<Guid> CreateTagAsync(CreateTagRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateTagRequest, Guid>("/api/sales/tags", request, ct);

    public Task AddProductTagAsync(
        Guid productId, AddProductTagRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/sales/products/{productId}/tags", request, ct);

    public Task RemoveProductTagAsync(
        Guid productId, Guid tagId, Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return DeleteAsync($"/api/sales/products/{productId}/tags/{tagId}{qs}", ct);
    }

    // =========================================================================
    // SALES — Product Lifecycle (NEW — multi-state Draft/Active/Deprecated/
    // Retired, additive to the existing simple ActivateProductAsync/
    // DeactivateProductAsync above, which remain untouched)
    // =========================================================================

    public Task TransitionProductLifecycleAsync(
        Guid productId, TransitionProductLifecycleRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/products/{productId}/lifecycle", request, ct);

    // =========================================================================
    // SALES — Product Bundle Components — post-creation CRUD (NEW — the
    // existing CreateProductBundleAsync above is create-time-only; there was
    // previously no way to add/update/remove/reorder a component on an
    // existing bundle, confirmed by ProductBundle.cs having AddComponent()/
    // RemoveComponent() domain methods with no Application/API layer wired
    // to them at all beyond bundle creation)
    // =========================================================================

    public Task<BundleComponentMutationResult?> AddBundleComponentAsync(
        Guid productId, AddBundleComponentRequest request, CancellationToken ct = default) =>
        PostClassAsync<AddBundleComponentRequest, BundleComponentMutationResult>(
            $"/api/sales/products/{productId}/bundle/components", request, ct);

    public Task<BundleComponentMutationResult?> UpdateBundleComponentAsync(
        Guid componentId, UpdateBundleComponentRequest request, CancellationToken ct = default) =>
        PutClassAsync<UpdateBundleComponentRequest, BundleComponentMutationResult>(
            $"/api/sales/products/bundle/components/{componentId}", request, ct);

    public Task RemoveBundleComponentAsync(
        Guid componentId, Guid tenantId, Guid businessUnitId,
        Guid actorUserId, string actorDisplayName, string actorEmail, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()),
            ("actorUserId", actorUserId.ToString()), ("actorDisplayName", actorDisplayName),
            ("actorEmail", actorEmail));
        return DeleteAsync($"/api/sales/products/bundle/components/{componentId}{qs}", ct);
    }

    public Task MoveBundleComponentAsync(
        Guid componentId, MoveBundleComponentRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/products/bundle/components/{componentId}/move", request, ct);



    // =========================================================================
    // SALES — Price Books
    // =========================================================================

    public Task<IReadOnlyList<PriceBookSummaryDto>?> ListPriceBooksAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<PriceBookSummaryDto>>($"/api/sales/price-books{qs}", ct);
    }

    public Task<IReadOnlyList<ProductSummaryDto>?> ListProductsForPriceBookAsync(
    Guid priceBookId, Guid tenantId, CancellationToken ct = default) =>
    GetAsync<IReadOnlyList<ProductSummaryDto>>($"/api/sales/price-books/{priceBookId}/products?tenantId={tenantId}", ct);

    public Task<Guid> CreatePriceBookAsync(CreatePriceBookRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreatePriceBookRequest, Guid>("/api/sales/price-books", request, ct);

    public Task<Guid> AddPriceBookEntryAsync(
        Guid priceBookId, AddPriceBookEntryRequest request, CancellationToken ct = default) =>
        PostStructAsync<AddPriceBookEntryRequest, Guid>(
            $"/api/sales/price-books/{priceBookId}/entries", request, ct);

    public Task UpdatePriceBookEntryAsync(
        Guid priceBookId, Guid entryId, UpdatePriceBookEntryRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/price-books/{priceBookId}/entries/{entryId}", request, ct);

    public Task<IReadOnlyList<PriceBookEntryDto>?> ListPriceBookEntriesAsync(
    Guid priceBookId, Guid tenantId, CancellationToken ct = default) =>
    GetAsync<IReadOnlyList<PriceBookEntryDto>>(
        $"/api/sales/price-books/{priceBookId}/entries?tenantId={tenantId}", ct);

    // =========================================================================
    // SALES — Price Rules
    // =========================================================================
    // NOTE: returns the Application-layer PriceRuleSummaryDto directly (via the
    // existing `using IESEnterprise.SalesManagement.Application.Queries;` at the
    // top of this file) — deliberately NOT re-declared as a local record here.
    // PriceBookSummaryDto below IS locally re-declared with a different shape
    // than the server actually returns (Id/ItemCount vs PriceBookId/EntryCount),
    // which silently deserializes those two fields to default values. Flagging,
    // not fixing here — out of scope for this change. Follow the Application-DTO
    // pattern for new additions to avoid repeating that bug.

    public Task<IReadOnlyList<PriceRuleSummaryDto>?> ListPriceRulesAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<PriceRuleSummaryDto>>($"/api/sales/price-rules{qs}", ct);
    }

    public Task<Guid> CreatePriceRuleAsync(CreatePriceRuleRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreatePriceRuleRequest, Guid>("/api/sales/price-rules", request, ct);

    public Task<Guid> AddPriceRuleConditionAsync(
        Guid priceRuleId, AddPriceRuleConditionRequest request, CancellationToken ct = default) =>
        PostStructAsync<AddPriceRuleConditionRequest, Guid>(
            $"/api/sales/price-rules/{priceRuleId}/conditions", request, ct);

    // =========================================================================
    // SALES — Discount Schedules
    // =========================================================================

    public Task<IReadOnlyList<DiscountScheduleSummaryDto>?> ListDiscountSchedulesAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<DiscountScheduleSummaryDto>>($"/api/sales/discount-schedules{qs}", ct);
    }

    public Task<Guid> CreateDiscountScheduleAsync(
        CreateDiscountScheduleRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateDiscountScheduleRequest, Guid>("/api/sales/discount-schedules", request, ct);

    public Task<Guid> AddDiscountScheduleTierAsync(
        Guid discountScheduleId, AddDiscountScheduleTierRequest request, CancellationToken ct = default) =>
        PostStructAsync<AddDiscountScheduleTierRequest, Guid>(
            $"/api/sales/discount-schedules/{discountScheduleId}/tiers", request, ct);

    // =========================================================================
    // SALES — Methods & Territories
    // =========================================================================

    public Task<IReadOnlyList<SalesMethodDto>?> ListSalesMethodsAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<SalesMethodDto>>($"/api/sales/methods{qs}", ct);
    }

    public Task<Guid> CreateSalesMethodAsync(CreateSalesMethodRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateSalesMethodRequest, Guid>("/api/sales/methods", request, ct);

    public Task<IReadOnlyList<SalesTerritoryDto>?> ListTerritoriesAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<SalesTerritoryDto>>($"/api/sales/territories{qs}", ct);
    }

    public Task<Guid> CreateTerritoryAsync(CreateTerritoryRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateTerritoryRequest, Guid>("/api/sales/territories", request, ct);

    public Task AssignRepresentativeAsync(Guid id, AssignRepresentativeRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/sales/territories/{id}/representatives", request, ct);
    public Task UpdatePipelineStageAsync(
    Guid opportunityId, UpdatePipelineStageRequest request, CancellationToken ct = default) =>
    PutAsync($"/api/sales/pipeline/{opportunityId}/stage", request, ct);

    public Task<IReadOnlyList<TerritoryAccountAssignmentDto>?> ListTerritoryAccountAssignmentsAsync(
    Guid tenantId, Guid territoryId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<TerritoryAccountAssignmentDto>>(
            $"/api/sales/territories/{territoryId}/accounts{qs}", ct);
    }

    public Task AssignAccountToTerritoryAsync(
        Guid territoryId, AssignAccountToTerritoryRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/sales/territories/{territoryId}/accounts", request, ct);

    public Task EndTerritoryAccountAssignmentAsync(
        Guid assignmentId, EndTerritoryAssignmentRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/territory-assignments/{assignmentId}/end", request, ct);

    public Task<IReadOnlyList<SalesQuotaDto>?> ListSalesQuotasAsync(
    Guid tenantId, string? periodType = null, DateOnly? periodStart = null, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("periodType", periodType),
            ("periodStart", periodStart?.ToString("yyyy-MM-dd")));
        return GetAsync<IReadOnlyList<SalesQuotaDto>>($"/api/sales/quotas{qs}", ct);
    }

    public Task SetSalesQuotaAsync(SetSalesQuotaRequest request, CancellationToken ct = default) =>
        PutAsync("/api/sales/quotas", request, ct);

    public Task<IReadOnlyList<QuotaMismatchWarningDto>?> GetQuotaMismatchWarningsAsync(
        Guid tenantId, DateOnly periodStart, string periodType = "Month", CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("periodStart", periodStart.ToString("yyyy-MM-dd")),
            ("periodType", periodType));
        return GetAsync<IReadOnlyList<QuotaMismatchWarningDto>>(
            $"/api/sales/quotas/mismatch-warnings{qs}", ct);
    }

    // =========================================================================
    // CAMPAIGN — Segments
    // =========================================================================

    public Task<IReadOnlyList<CampaignSegmentDto>?> ListSegmentsAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<CampaignSegmentDto>>($"/api/campaigns/segments{qs}", ct);
    }

    // Alias used by CampaignSegments.razor (rule: do not break existing screens)
    public Task<IReadOnlyList<CampaignSegmentDto>?> ListCampaignSegmentsAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
        => ListSegmentsAsync(tenantId, businessUnitId, ct);

    public Task<Guid> CreateSegmentAsync(CreateCampaignSegmentRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateCampaignSegmentRequest, Guid>("/api/campaigns/segments", request, ct);

    public Task ArchiveSegmentAsync(Guid id, ArchiveCampaignSegmentRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/campaigns/segments/{id}/archive", request, ct);

    // Alias used by existing screens
    public Task<Guid> CreateCampaignSegmentAsync(CreateCampaignSegmentRequest request, CancellationToken ct = default)
        => CreateSegmentAsync(request, ct);


    // ── ADD to SDR, near the other Campaign methods ────────────────────

    public async Task<IReadOnlyList<SdrNotificationDto>> ListMySdrNotificationsAsync(
        Guid tenantId, Guid businessUnitId, Guid userId, IReadOnlyList<string> roles,
        CancellationToken ct = default) =>
        await GetAsync<IReadOnlyList<SdrNotificationDto>>(
            $"/api/campaigns/sdr-notifications?tenantId={tenantId}&businessUnitId={businessUnitId}" +
            $"&userId={userId}&roles={Uri.EscapeDataString(string.Join(',', roles))}", ct)
        ?? [];

    //public async Task<int> GetUnreadSdrNotificationCountAsync(
    //    Guid tenantId, Guid businessUnitId, Guid userId, IReadOnlyList<string> roles,
    //    CancellationToken ct = default) =>
    //    await GetAsync<int>(
    //        $"/api/campaigns/sdr-notifications/unread-count?tenantId={tenantId}&businessUnitId={businessUnitId}" +
    //        $"&userId={userId}&roles={Uri.EscapeDataString(string.Join(',', roles))}", ct);

    public async Task<int> GetUnreadSdrNotificationCountAsync(
    Guid tenantId, Guid businessUnitId, Guid userId, IReadOnlyList<string> roles,
    CancellationToken ct = default)
    {
        var uri = $"/api/campaigns/sdr-notifications/unread-count?tenantId={tenantId}&businessUnitId={businessUnitId}" +
                  $"&userId={userId}&roles={Uri.EscapeDataString(string.Join(',', roles))}";

        // 1. Fetch as string to satisfy the 'where T : class' constraint
        var responseString = await GetAsync<string>(uri, ct);

        // 2. Parse to int (defaults to 0 if the API returns null/empty on error)
        return int.TryParse(responseString, out int count) ? count : 0;
    }

    public Task MarkSdrNotificationReadAsync(
        Guid notificationId, Guid tenantId, Guid businessUnitId, Guid userId, CancellationToken ct = default) =>
        PostAsync($"/api/campaigns/sdr-notifications/{notificationId}/read",
            new MarkSdrNotificationReadRequest(tenantId, businessUnitId, userId), ct);


    // =========================================================================
    // CAMPAIGN — Single Send
    // =========================================================================

    public Task<IReadOnlyList<SingleSendCampaignDto>?> ListSingleSendCampaignsAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<SingleSendCampaignDto>>($"/api/campaigns/single-send{qs}", ct);
    }

    public Task<Guid> CreateSingleSendCampaignAsync(CreateSingleSendCampaignRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateSingleSendCampaignRequest, Guid>("/api/campaigns/single-send", request, ct);

    public Task<Guid> CreateAbTestCampaignAsync(CreateAbTestCampaignRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateAbTestCampaignRequest, Guid>("/api/campaigns/single-send/ab-test", request, ct);

    public Task ScheduleCampaignAsync(Guid id, ScheduleCampaignRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/campaigns/single-send/{id}/schedule", request, ct);

    public Task SelectWinningVariantAsync(Guid id, SelectWinningVariantRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/campaigns/single-send/{id}/winner", request, ct);

    // =========================================================================
    // CAMPAIGN — Workflow
    // =========================================================================

    public Task<IReadOnlyList<WorkflowCampaignDto>?> ListWorkflowCampaignsAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<WorkflowCampaignDto>>($"/api/campaigns/workflows{qs}", ct);
    }

    public Task<Guid> CreateWorkflowCampaignAsync(CreateWorkflowCampaignRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateWorkflowCampaignRequest, Guid>("/api/campaigns/workflows", request, ct);

    public async Task AddWorkflowStepAsync(
        AddWorkflowStepRequest request, CancellationToken ct = default)
    {
        // Send the request object directly so property names match the backend DTO exactly
        await PostAsync("/api/campaigns/workflow/steps", request, ct);
    }

    public async Task RemoveWorkflowStepAsync(RemoveWorkflowStepRequest request, CancellationToken ct = default)
    {
        await PostAsync("/api/campaigns/workflow/steps/remove", request, ct);
    }

    // POST /api/campaigns/workflow/transitions
    public async Task AddWorkflowTransitionAsync(
        AddWorkflowTransitionRequest request, CancellationToken ct = default)
    {
        await PostAsync("/api/campaigns/workflow/transitions", request, ct);
    }

    // POST /api/campaigns/workflow/activate
    public async Task ActivateWorkflowCampaignAsync(
        ActivateWorkflowCampaignRequest request, CancellationToken ct = default)
    {
        await PostAsync("/api/campaigns/workflow/activate", request, ct);
    }

    // PUT /api/campaigns/workflows/{id}/resume  (new endpoint needed)
    public Task ResumeWorkflowCampaignAsync(
        ResumeWorkflowCampaignRequest req, CancellationToken ct = default)
        => PutAsync(
            $"/api/campaigns/workflows/{req.CampaignId}/resume",
            new { req.TenantId, req.BusinessUnitId },
            ct);

    //public Task PauseWorkflowAsync(Guid id, PauseWorkflowCampaignRequest request, CancellationToken ct = default) =>
    //    PutAsync($"/api/campaigns/workflows/{id}/pause", request, ct);
    public Task<WorkflowCampaignDetailDto?> GetWorkflowCampaignAsync(
    Guid tenantId, Guid campaignId, CancellationToken ct = default)
    => GetAsync<WorkflowCampaignDetailDto>(
        $"/api/campaigns/workflow/{campaignId}?tenantId={tenantId}");


    // PUT /api/campaigns/workflows/{id}/pause  (endpoint exists — method was missing)
    public Task PauseWorkflowCampaignAsync(
        PauseWorkflowCampaignRequest req, CancellationToken ct = default)
        => PutAsync(
            $"/api/campaigns/workflows/{req.CampaignId}/pause",
            new { req.TenantId, req.BusinessUnitId },
            ct);


    // POST /api/campaigns/workflows/{id}/delete  (new endpoint needed, Draft only)
    public Task DeleteWorkflowCampaignAsync(
        DeleteWorkflowCampaignRequest req, CancellationToken ct = default)
        => PostAsync(
            $"/api/campaigns/workflows/{req.CampaignId}/delete",
            new { req.TenantId, req.BusinessUnitId },
            ct);


    // =========================================================================
    // CAMPAIGN — Enrollments & Responses
    // =========================================================================

    public Task<IReadOnlyList<EnrollmentDto>?> ListEnrollmentsAsync(
        Guid tenantId, Guid businessUnitId, Guid campaignId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()),
            ("campaignId", campaignId.ToString()));
        return GetAsync<IReadOnlyList<EnrollmentDto>>($"/api/campaigns/enrollments{qs}", ct);
    }

    public Task AdvanceEnrollmentStepAsync(
        AdvanceEnrollmentStepRequest request, CancellationToken ct = default)
        => PostAsync($"/api/campaigns/enrollments/{request.EnrollmentId}/advance", request);

    public Task<Guid> EnrollContactAsync(EnrollContactRequest request, CancellationToken ct = default) =>
        PostStructAsync<EnrollContactRequest, Guid>("/api/campaigns/enrollments", request, ct);

    public Task ExitEnrollmentAsync(ExitEnrollmentRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/campaigns/enrollments/{request.CampaignEnrollmentId}/exit", request, ct);

    public Task<IReadOnlyList<CampaignResponseDto>?> ListResponsesAsync(
        Guid tenantId, Guid businessUnitId, Guid campaignId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()),
            ("campaignId", campaignId.ToString()));
        return GetAsync<IReadOnlyList<CampaignResponseDto>>($"/api/campaigns/responses{qs}", ct);
    }

    // Alias used by existing screens
    public Task<IReadOnlyList<CampaignResponseDto>?> ListCampaignResponsesAsync(
        Guid tenantId, Guid businessUnitId, Guid campaignId, CancellationToken ct = default)
        => ListResponsesAsync(tenantId, businessUnitId, campaignId, ct);

    public Task<Guid> RecordResponseAsync(RecordCampaignResponseRequest request, CancellationToken ct = default) =>
        PostStructAsync<RecordCampaignResponseRequest, Guid>("/api/campaigns/responses", request, ct);

    // Alias used by existing screens
    public Task<Guid> RecordCampaignResponseAsync(RecordCampaignResponseRequest request, CancellationToken ct = default)
        => RecordResponseAsync(request, ct);

    // =========================================================================
    // CAMPAIGN — Single Send detail + actions
    // =========================================================================

    // GET /api/campaigns/single-send/{id}?tenantId=&businessUnitId=
    public Task<SingleSendCampaignDetailDto?> GetSingleSendCampaignAsync(
        Guid tenantId, Guid businessUnitId, Guid campaignId, CancellationToken ct = default)
        => GetAsync<SingleSendCampaignDetailDto>(
            $"/api/campaigns/single-send/{campaignId}?tenantId={tenantId}&businessUnitId={businessUnitId}", ct);

    // GET /api/campaigns/single-send/{id}/send-status?tenantId=
    public Task<CampaignSendStatusDto?> GetSendStatusAsync(
        Guid tenantId, Guid campaignId, CancellationToken ct = default)
        => GetAsync<CampaignSendStatusDto>(
            $"/api/campaigns/single-send/{campaignId}/send-status?tenantId={tenantId}", ct);

    // GET /api/campaigns/single-send/{id}/performance?tenantId=&businessUnitId=
    public Task<CampaignPerformanceDto?> GetCampaignPerformanceAsync(
        Guid tenantId, Guid businessUnitId, Guid campaignId, CancellationToken ct = default)
        => GetAsync<CampaignPerformanceDto>(
            $"/api/campaigns/single-send/{campaignId}/performance?tenantId={tenantId}&businessUnitId={businessUnitId}", ct);


    // PUT /api/campaigns/single-send/{id}/schedule
    // ScheduledAt sent as DateTimeOffset to match ScheduleCampaignApiRequest on the server.
    public Task ScheduleSingleSendCampaignAsync(
        ScheduleSingleSendCampaignRequest req, CancellationToken ct = default)
        => PutAsync(
            $"/api/campaigns/single-send/{req.CampaignId}/schedule",
            new { req.TenantId, req.BusinessUnitId, ScheduledAt = new DateTimeOffset(req.ScheduledAt, TimeSpan.Zero) },
            ct);

    // POST /api/campaigns/single-send/{id}/cancel
    public Task CancelSingleSendCampaignAsync(
        CancelSingleSendCampaignRequest req, CancellationToken ct = default)
        => PostAsync(
            $"/api/campaigns/single-send/{req.CampaignId}/cancel",
            new { req.TenantId, req.BusinessUnitId },
            ct);

    // DELETE /api/campaigns/single-send/{id}  (Draft only)
    public Task DeleteSingleSendCampaignAsync(
        DeleteSingleSendCampaignRequest req, CancellationToken ct = default)
        => PostAsync(
            $"/api/campaigns/single-send/{req.CampaignId}/delete",
            new { req.TenantId, req.BusinessUnitId },
            ct);

    // PUT /api/campaigns/single-send/{id}/update
    public Task UpdateSingleSendCampaignAsync(
        UpdateSingleSendCampaignRequest req, CancellationToken ct = default)
        => PutAsync(
            $"/api/campaigns/single-send/{req.CampaignId}/update",
            new { req.TenantId, req.BusinessUnitId, req.Name, req.ScheduledAt },
            ct);


    // =========================================================================
    // CAMPAIGN — Segment actions
    // =========================================================================

    // PUT /api/campaigns/segments/{id}/archive  (endpoint exists — method was missing)
    public Task ArchiveCampaignSegmentAsync(
        ArchiveCampaignSegmentRequest req, CancellationToken ct = default)
        => PutAsync(
            $"/api/campaigns/segments/{req.SegmentId}/archive",
            new { req.TenantId, req.BusinessUnitId },
            ct);

    // PUT /api/campaigns/segments/{id}/unarchive  (new endpoint needed)
    public Task UnarchiveCampaignSegmentAsync(
        UnarchiveCampaignSegmentRequest req, CancellationToken ct = default)
        => PutAsync(
            $"/api/campaigns/segments/{req.SegmentId}/unarchive",
            new { req.TenantId, req.BusinessUnitId },
            ct);

    // PUT /api/campaigns/segments/{id}/rename  (new endpoint needed)
    public Task RenameCampaignSegmentAsync(
        RenameCampaignSegmentRequest req, CancellationToken ct = default)
        => PutAsync(
            $"/api/campaigns/segments/{req.SegmentId}/rename",
            new { req.TenantId, req.BusinessUnitId, req.Name },
            ct);
    // =========================================================================
    // CAMPAIGN — Email Templates (Session 0)
    // =========================================================================

    public Task<IReadOnlyList<EmailTemplateDto>?> ListEmailTemplatesAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<EmailTemplateDto>>($"/api/campaigns/templates{qs}", ct);
    }

    public Task<EmailTemplateDetailDto?> GetEmailTemplateAsync(
        Guid tenantId, Guid templateId, CancellationToken ct = default)
        => GetAsync<EmailTemplateDetailDto>($"/api/campaigns/templates/{templateId}?tenantId={tenantId}", ct);

    public Task<Guid> CreateEmailTemplateAsync(CreateEmailTemplateRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateEmailTemplateRequest, Guid>("/api/campaigns/templates", request, ct);

    public Task UpdateEmailTemplateAsync(Guid id, UpdateEmailTemplateRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/campaigns/templates/{id}", request, ct);

    public Task ArchiveEmailTemplateAsync(Guid id, SimpleCampaignRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/campaigns/templates/{id}/archive", request, ct);

    public Task UnarchiveEmailTemplateAsync(Guid id, SimpleCampaignRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/campaigns/templates/{id}/unarchive", request, ct);

    public Task<IReadOnlyList<SegmentMemberDto>?> GetSegmentMembersAsync(
        Guid tenantId, Guid segmentId, CancellationToken ct = default)
        => GetAsync<IReadOnlyList<SegmentMemberDto>>($"/api/campaigns/segments/{segmentId}/members?tenantId={tenantId}", ct);

    public Task AddSegmentMembersAsync(
        Guid segmentId, AddSegmentMembersRequest request, CancellationToken ct = default)
        => PostAsync($"/api/campaigns/segments/{segmentId}/members", request, ct);

    public Task RemoveSegmentMemberAsync(
        Guid segmentId, Guid contactId, Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
        => DeleteAsync($"/api/campaigns/segments/{segmentId}/members/{contactId}?tenantId={tenantId}&businessUnitId={businessUnitId}", ct);
    // =========================================================================
    // SECURITY — Users
    // =========================================================================

    /// <summary>Paged, filtered user list. Maps to GET /api/security/users.</summary>
    public Task<PagedResultDto<UserSummaryDto>?> ListUsersAsync(
        Guid tenantId,
        bool? isActiveFilter = null,
        string? searchTerm = null,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("isActive", isActiveFilter?.ToString()),
            ("search", searchTerm),
            ("page", page.ToString()),
            ("pageSize", pageSize.ToString()));
        return GetAsync<PagedResultDto<UserSummaryDto>>($"/api/security/users{qs}", ct);
    }

    /// <summary>Cursor-paginated WhatsApp template list. Maps to GET /api/whatsapp-config/templates.
    /// No arbitrary page-jump — Meta's list is cursor-based (addendum §2 items 1/10), so
    /// only forward/back-one-page is supported, matching UserList.razor's UI shape even
    /// though the underlying mechanism differs from ListUsersAsync's offset paging.</summary>
    public Task<WhatsAppTemplatePageDto?> ListWhatsAppTemplatesAsync(
        Guid tenantId,
        Guid? businessUnitId,
        string? afterCursor = null,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("businessUnitId", businessUnitId?.ToString()),
            ("afterCursor", afterCursor),
            ("pageSize", pageSize.ToString()));
        return GetAsync<WhatsAppTemplatePageDto>($"/api/whatsapp-config/templates{qs}", ct);
    }

    /// <summary>Full user detail including role assignments and data access policies.</summary>
    public Task<UserDetailDto?> GetUserDetailAsync(
        Guid userId, Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<UserDetailDto>($"/api/security/users/{userId}{qs}", ct);
    }

    /// <summary>
    /// Creates a new user. Maps to POST /api/security/users.
    /// Session 6: response now carries an optional MaxUsers soft-warn flag
    /// alongside the created UserId — creation always succeeds regardless
    /// (Decision #4: MaxUsers is soft-warn, never blocking).
    /// </summary>
    public Task<CreateUserResponseDto?> CreateUserAsync(
        Guid tenantId, string email, string fullName, string password,
        CancellationToken ct = default) =>
        PostClassAsync<CreateUserApiRequest, CreateUserResponseDto>("/api/security/users",
            new CreateUserApiRequest(tenantId, email, fullName, password), ct);

    /// <summary>Updates the user's displayed full name.</summary>
    public Task UpdateUserFullNameAsync(
        Guid userId, Guid tenantId, string newFullName, CancellationToken ct = default) =>
        PutAsync($"/api/security/users/{userId}/full-name",
            new UpdateUserFullNameRequest(tenantId, newFullName), ct);

    /// <summary>Deactivates a user. RequestingUserId is the currently logged-in user's Id.</summary>
    public Task DeactivateUserAsync(
        Guid userId, Guid tenantId, Guid requestingUserId, CancellationToken ct = default) =>
        PostAsync($"/api/security/users/{userId}/deactivate",
            new DeactivateUserRequest(tenantId, requestingUserId), ct);

    /// <summary>
    /// Self-service theme preference update. RequestingUserId must equal userId —
    /// the handler enforces this server-side (self-service only, no admin override).
    /// Pass theme = null to clear the preference and fall back to the app default.
    /// NOTE: request shape (TenantId, RequestingUserId, Theme) mirrors
    /// DeactivateUserRequest's self-referential pattern above. Not verified
    /// against the actual SecurityEndpoints.cs / command record — confirm before
    /// treating this as load-bearing.
    /// </summary>
    public Task UpdateThemePreferenceAsync(
        Guid userId, Guid tenantId, Guid requestingUserId, string? theme, CancellationToken ct = default) =>
        PutAsync($"/api/security/users/{userId}/theme-preference",
            new UpdateThemePreferenceRequest(tenantId, requestingUserId, theme), ct);

    /// <summary>Reactivates a previously deactivated user.</summary>
    public Task ReactivateUserAsync(
        Guid userId, Guid tenantId, CancellationToken ct = default) =>
        PostAsync($"/api/security/users/{userId}/reactivate",
            new ReactivateUserRequest(tenantId), ct);

    /// <summary>Admin password reset — no current password required.</summary>
    public Task ResetUserPasswordAsync(
        Guid userId, Guid tenantId, string newPassword, CancellationToken ct = default) =>
        PostAsync($"/api/security/users/{userId}/reset-password",
            new ResetUserPasswordRequest(tenantId, newPassword), ct);

    /// <summary>Lists users by their assigned role.</summary>
    public async Task<IReadOnlyList<AssignableUserDto>> ListUsersByRoleAsync(
        Guid tenantId, string roleName, CancellationToken ct = default) =>
        await GetAsync<IReadOnlyList<AssignableUserDto>>(
            $"/api/security/users/by-role?tenantId={tenantId}&roleName={Uri.EscapeDataString(roleName)}", ct)
        ?? [];
    // =========================================================================
    // SECURITY — Role Assignments
    // =========================================================================

    /// <summary>
    /// Assigns a role to a user at tenant level (ADR-007 replaced — roles are now global).
    /// Maps to POST /api/security/users/{userId}/roles.
    /// </summary>
    public Task<Guid> AssignRoleToUserAsync(
        Guid userId, Guid roleId, Guid tenantId,
        CancellationToken ct = default) =>
        PostStructAsync<AssignRoleToUserRequest, Guid>(
            $"/api/security/users/{userId}/roles",
            new AssignRoleToUserRequest(tenantId, roleId), ct);

    /// <summary>
    /// Revokes a role from a user by natural key (RoleId only — roles are tenant-global).
    /// Maps to DELETE /api/security/users/{userId}/roles/{roleId}?tenantId=&amp;requestingUserId=
    /// RequestingUserId is written to RevokedBy for audit trail (Issue #45).
    /// </summary>
    public Task RevokeRoleFromUserAsync(
        Guid userId, Guid roleId, Guid requestingUserId, Guid tenantId,
        CancellationToken ct = default) =>
        DeleteAsync(
            $"/api/security/users/{userId}/roles/{roleId}" +
            $"?tenantId={tenantId}&requestingUserId={requestingUserId}", ct);

    // =========================================================================
    // SECURITY — Data Access Policy Assignments
    // =========================================================================

    /// <summary>
    /// Assigns a DataAccessPolicy to a user.
    /// Maps to POST /api/security/users/{userId}/policies.
    /// Request record field order: UserId, PolicyId, TenantId (matches existing record).
    /// </summary>
    public Task AssignDataAccessPolicyToUserAsync(
        Guid userId, Guid policyId, Guid tenantId,
        CancellationToken ct = default) =>
        PostAsync(
            $"/api/security/users/{userId}/policies",
            new AssignDataAccessPolicyToUserRequest(userId, policyId, tenantId), ct);

    /// <summary>
    /// Revokes a DataAccessPolicy from a user.
    /// Maps to DELETE /api/security/users/{userId}/policies/{policyId}?tenantId=
    /// </summary>
    public Task RevokeDataAccessPolicyFromUserAsync(
        Guid userId, Guid DataAccessPolicyId, Guid tenantId,
        CancellationToken ct = default) =>
        DeleteAsync(
            $"/api/security/users/{userId}/policies/{DataAccessPolicyId}?tenantId={tenantId}", ct);

    // =========================================================================
    // SECURITY — Roles
    // =========================================================================

    /// <summary>Lists all ApplicationRoles for the tenant.</summary>
    public Task<IReadOnlyList<ApplicationRoleDto>?> ListApplicationRolesAsync(
        Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<ApplicationRoleDto>>($"/api/security/roles{qs}", ct);
    }

    /// <summary>Creates a new ApplicationRole. Maps to POST /api/security/roles.</summary>
    public Task<Guid> CreateApplicationRoleAsync(
        CreateApplicationRoleRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateApplicationRoleRequest, Guid>("/api/security/roles", request, ct);

    // =========================================================================
    // SECURITY — Data Access Policies
    // =========================================================================

    /// <summary>Lists all DataAccessPolicies for the tenant.</summary>
    public Task<IReadOnlyList<DataAccessPolicyDto>?> ListDataAccessPoliciesAsync(
        Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<DataAccessPolicyDto>>($"/api/security/policies{qs}", ct);
    }

    public Task<Guid> CreateDataAccessPolicyAsync(
        CreateDataAccessPolicyRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateDataAccessPolicyRequest, Guid>("/api/security/policies", request, ct);

    public Task UpdateDataAccessPolicyAsync(
        UpdateDataAccessPolicyRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/security/policies/{request.PolicyId}", request, ct);

    // =========================================================================
    // Helpers
    // =========================================================================

    private static string BuildQueryString(params (string Key, string? Value)[] pairs)
    {
        var parts = pairs
            .Where(p => !string.IsNullOrEmpty(p.Value))
            .Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value!)}");
        var qs = string.Join("&", parts);
        return string.IsNullOrEmpty(qs) ? string.Empty : $"?{qs}";
    }

    // Inside the ApiClient class:
    public async Task<IReadOnlyList<GlobalSearchResultDto>?> GlobalSearchAsync(
        Guid tenantId, Guid businessUnitId, string term, CancellationToken ct = default) =>
        await GetAsync<List<GlobalSearchResultDto>>(
            $"/api/search?tenantId={tenantId}&businessUnitId={businessUnitId}&term={Uri.EscapeDataString(term)}",
            ct);

    public Task<IReadOnlyList<ActivityResponse>?> GetActivityTimelineAsync(Guid tenantId, string relatedEntityType, Guid relatedEntityId)
    => GetAsync<IReadOnlyList<ActivityResponse>>($"/api/activities?tenantId={tenantId}&relatedEntityType={relatedEntityType}&relatedEntityId={relatedEntityId}");

    public Task<IReadOnlyList<ActivityResponse>?> GetMyOpenActivityTasksAsync(Guid tenantId, Guid userId)
        => GetAsync<IReadOnlyList<ActivityResponse>>($"/api/activities/my-tasks?tenantId={tenantId}&userId={userId}");

    public Task CreateActivityTaskAsync(CreateTaskRequest request) => PostAsync("/api/activities/tasks", request);
    public Task LogActivityCallAsync(LogCallRequest request) => PostAsync("/api/activities/calls", request);
    public Task ScheduleActivityCallAsync(ScheduleCallRequest request) => PostAsync("/api/activities/calls/schedule", request);
    public Task LogActivityMeetingAsync(LogMeetingRequest request) => PostAsync("/api/activities/meetings", request);
    public Task CreateActivityNoteAsync(CreateNoteRequest request) => PostAsync("/api/activities/notes", request);

    public Task CompleteActivityAsync(Guid activityId, Guid tenantId, Guid businessUnitId, Guid completedByUserId)
        => PostAsync($"/api/activities/{activityId}/complete",
            new CompleteActivityRequest(tenantId, businessUnitId, completedByUserId));

    public Task RescheduleActivityTaskAsync(Guid activityId, Guid tenantId, Guid businessUnitId, DateTimeOffset newDueAt)
        => PostAsync($"/api/activities/{activityId}/reschedule",
            new RescheduleActivityRequest(tenantId, businessUnitId, newDueAt));

    public Task<Guid> SendWhatsAppMessageAsync(
    Guid tenantId, Guid businessUnitId, string relatedEntityType, Guid relatedEntityId,
    string toPhoneE164, string body, Guid sentByUserId) =>
    PostStructAsync<SendWhatsAppMessageRequest, Guid>("/api/activities/whatsapp",
        new SendWhatsAppMessageRequest(tenantId, businessUnitId, relatedEntityType, relatedEntityId,
            toPhoneE164, body, sentByUserId));
}

// =============================================================================
// REQUEST / RESPONSE DTOs — all at file level, same file (rule 5.18)
// =============================================================================

// Top-level record, bottom of ApiClient.cs — mirrors the server's
// GlobalSearchResult exactly (EntityType, EntityId, Title, Subtitle, RouteHint).
public sealed record GlobalSearchResultDto(
    string EntityType, Guid EntityId, string Title, string? Subtitle, string RouteHint);

// ── Platform ──────────────────────────────────────────────────────────────────
public sealed record TenantSummaryDto(Guid Id, string Slug, string CompanyName, string Status, DateTimeOffset CreatedAt);
public sealed record TenantDetailDto(Guid Id, string Slug, string CompanyName, string Status, string OwnerEmail, string Template, DateTimeOffset CreatedAt);
public sealed record CreateTenantRequest(string TenantSlug, string CompanyName, string OwnerEmail, string TemplateCode, List<string> EnabledModules);

// ── Enterprise Structure — Enterprise ────────────────────────────────────────
public sealed record CreateEnterpriseRequest(Guid TenantId, string Name, string? Description);
public sealed record EnterpriseDto(Guid Id, string Name, string? Description, DateTimeOffset InitialisedAt);

// ── Enterprise Structure — Legal ─────────────────────────────────────────────
public sealed record CreateLegalEntityRequest(Guid TenantId, Guid EnterpriseId, string Name);
public sealed record LegalEntityDto(Guid Id, Guid EnterpriseId, string Name, bool IsActive, DateTimeOffset RegisteredAt);

public sealed record CreateLegalReportingUnitRequest(
    Guid TenantId, Guid LegalEntityId, string Name,
    string Jurisdiction, string TaxRegistrationNumber, string TaxJurisdiction,
    string AddressLine1, string? AddressLine2, string City, string Country, string? PostalCode);

public sealed record LegalReportingUnitDto(
    Guid Id, Guid LegalEntityId, string Name, string Jurisdiction, string TaxRegistrationNumber,
    string TaxJurisdiction, string AddressLine1, string? AddressLine2, string City, string Country,
    string? PostalCode, bool IsActive);

public record CreateLRURequest(
    Guid TenantId, Guid LegalEntityId,
    string Name, string Jurisdiction,
    string TaxRegistrationNumber, string TaxJurisdiction,
    string AddressLine1, string? AddressLine2,
    string City, string Country, string? PostalCode);


// ── Enterprise Structure — Division ──────────────────────────────────────────
public sealed record DivisionDto(Guid Id, Guid EnterpriseId, Guid? ParentDivisionId, string Name, string? Description, string Status, int Depth, DateTimeOffset CreatedAt);
public sealed record CreateDivisionRequest(Guid TenantId, Guid EnterpriseId, string Name, string? Description = null, Guid? ParentDivisionId = null);
public sealed record ActivateDivisionRequest(Guid TenantId, Guid DivisionId);
public sealed record DeactivateDivisionRequest(Guid TenantId, Guid DivisionId);
public record RenameDivisionRequest(Guid TenantId, Guid DivisionId, string NewName);

// ── Enterprise Structure — Business Unit ─────────────────────────────────────
public sealed record CreateBusinessUnitRequest(Guid TenantId, Guid DivisionId, Guid LegalReportingUnitId, string Name, string? Description = null);
public sealed record DeactivateBusinessUnitRequest(Guid TenantId, Guid BusinessUnitId);
public sealed record BusinessUnitDto(Guid Id, Guid DivisionId, Guid LegalReportingUnitId, string Name, string? Description, bool IsActive, DateTimeOffset CreatedAt);
public sealed record BuFlatDto(Guid Id, Guid DivisionId, string Name, bool IsActive);

// ── Enterprise Structure — Department ────────────────────────────────────────
public sealed record CreateDepartmentRequest(Guid TenantId, Guid EnterpriseId, string Code, string Name, string ScopeType, string CostCenterCode);
public sealed record AssignDepartmentToBusinessUnitRequest(Guid TenantId, Guid DepartmentId, Guid BusinessUnitId);
public sealed record DepartmentDto(Guid Id, Guid EnterpriseId, string Code, string Name, string ScopeType, string CostCenterCode, bool IsActive, List<DepartmentAssignmentDto> Assignments);
public sealed record DepartmentAssignmentDto(Guid Id, Guid BusinessUnitId, bool IsActive, DateTimeOffset AssignedAt);
public sealed record DeactivateDepartmentRequest(Guid TenantId, Guid DepartmentId);
public sealed record GenerateDocumentNumberRequest(
    Guid TenantId, Guid BusinessUnitId, string DocumentType);

// ── Enterprise Structure — Document Numbering ──────────────────────────────────
public sealed record GenerateDocumentNumberResponse(
    string FullNumber, string NumberBase, string RevisionLabel);

public sealed record SaveDocumentNumberingConfigRequest(
    Guid TenantId, string DocumentType, string Prefix,
    List<string> PatternTokens, string Delimiter, int PaddingDigits, long StartingNumber);

public sealed record DocumentNumberingConfigDto(
    Guid Id, string DocumentType, string Prefix, List<string> PatternTokens,
    string Delimiter, int PaddingDigits, long NextSequenceValue);

// ── Financial Ledger ──────────────────────────────────────────────────────────
public sealed record InitialiseLedgerRequest(Guid TenantId, Guid BusinessUnitId, Guid LegalEntityId, string BaseCurrency);
public sealed record AddAccountSegmentRequest(Guid TenantId, Guid BusinessUnitId, Guid ChartOfAccountsId, string Code, string Name, string AccountType);
public sealed record OpenLedgerRequest(Guid TenantId, Guid BusinessUnitId, Guid LedgerId, bool ConfirmIrreversible);
public sealed record LedgerOverviewDto(Guid Id, string Status, string BaseCurrency, DateTimeOffset? OpenedAt);
public sealed record AccountSegmentDto(Guid Id, string Code, string Name, string AccountType);

// ── CRM ───────────────────────────────────────────────────────────────────────
public sealed record AccountResponse(
    Guid AccountId, Guid BusinessUnitId, string Name, string AccountType, string Industry,
    string? Website, string? Email, string? Phone, string? BillingCity, string? BillingCountry,
    bool IsActive, DateTimeOffset CreatedAt)
{
    public Guid Id => AccountId;
}

public sealed record ContactResponse(
    Guid ContactId, Guid AccountId, string FullName, string FirstName, string LastName,
    string? JobTitle, string? Email, string? Phone, bool IsPrimary, bool IsActive, DateTimeOffset CreatedAt,
    string? WhatsAppNumber = null, bool WhatsAppOptIn = false)
{
    public Guid Id => ContactId;
}

public sealed record CreateAccountApiRequest(
    Guid TenantId, Guid BusinessUnitId, string Name, string AccountType,
    string? Industry = null, string? Website = null, string? Email = null,
    string? Phone = null, string? BillingCity = null, string? BillingCountry = null);

public sealed record UpdateAccountApiRequest(
    Guid TenantId, Guid BusinessUnitId, string Name, string? Industry = null,
    string? Website = null, string? BillingCity = null, string? BillingCountry = null);

public sealed record DeactivateAccountApiRequest(Guid TenantId, Guid BusinessUnitId);

public sealed record BulkImportResultDto(int TotalRows, int SuccessCount, int FailureCount, List<BulkImportRowErrorDto> Errors);
public sealed record BulkImportRowErrorDto(int RowNumber, string Name, string Reason);
public sealed record LeadScoreSuggestionDto(
    int SuggestedScore, string Narrative,
    int? DaysSinceLastActivity, int ActivityCount, bool HasEstimatedBudget, decimal? EstimatedBudget,
    string Priority, bool HasContactLinked, bool HasAccountLinked);



// MULTI-NUMBER-PER-TENANT CHANGE (this session) — replaces the old
// WhatsAppConfigStatusResponse (single number, tenant-only) and
// SaveWhatsAppConfigRequest (same). BusinessUnitId = null represents the
// tenant-wide default/fallback number, not a specific BU's number —
// mirrors the gateway's SetBusinessUnitConfigAsync vs.
// SetTenantDefaultConfigAsync split.
public sealed record WhatsAppBusinessUnitConfigDto(
    Guid? BusinessUnitId, string? BusinessUnitName, bool IsConfigured, string? PhoneNumberId, string? WabaId = null);
public sealed record SaveWhatsAppConfigRequest(
    Guid TenantId, Guid? BusinessUnitId, string ApiToken, string PhoneNumberId, string? WabaId = null);
public sealed record WhatsAppNumberEditorResult(Guid? BusinessUnitId, string PhoneNumberId, string ApiToken, string? WabaId = null);

// Analytics columns (Delivered/Read Rate) deliberately excluded from this
// list DTO — per the confirmed scope cut, those load on-demand per row,
// not at list-render time (batched-call/rate-limit risk).
public sealed record WhatsAppTemplateSummaryDto(string Name, string Language, string Category, string Status);

public sealed record PagedWhatsAppTemplatesDto(IReadOnlyList<WhatsAppTemplateSummaryDto> Items, string? NextCursor);

public sealed record WhatsAppInsightsStatusDto(bool Enabled);
public sealed record WhatsAppInsightsDailyDto(DateOnly Date, long Sent, long Delivered, long Read, long Clicked);
public sealed record WhatsAppInsightsDto(
    bool InsightsEnabled, int Days, long Sent, long Delivered, long Read, long Clicked,
    IReadOnlyList<WhatsAppInsightsDailyDto> Daily, bool ReadClickWindowLimited);

public sealed record CreateContactApiRequest(
    Guid TenantId, Guid BusinessUnitId, string FirstName, string LastName,
    string? JobTitle = null, string? Email = null, string? Phone = null, bool? IsPrimary = null,
    string? WhatsAppNumber = null, bool WhatsAppOptIn = false);

public sealed record UpdateContactApiRequest(
    Guid TenantId, Guid BusinessUnitId, string FirstName, string LastName,
    string? JobTitle = null, string? Email = null, string? Phone = null,
    string? WhatsAppNumber = null, bool WhatsAppOptIn = false);

public sealed record AccountSummaryDto(Guid Id, string Name, string AccountType, string? Industry, bool IsActive);
public sealed record AccountDetailDto(Guid Id, string Name, string AccountType, string? Industry, string? Email, string? Phone, bool IsActive);
public sealed record CreateAccountRequest(Guid TenantId, Guid BusinessUnitId, string Name, string AccountType, string? Industry);
public sealed record UpdateAccountRequest(Guid TenantId, Guid BusinessUnitId, string Name, string? Industry);
public sealed record DeactivateAccountRequest(Guid TenantId, Guid BusinessUnitId);
public sealed record ContactSummaryDto(Guid ContactId, string FirstName, string LastName, string? Email, bool IsActive);
public sealed record ContactDetailDto(Guid Id, string FirstName, string LastName, string? Email, string? Phone, Guid AccountId, bool IsActive);
public sealed record CreateContactRequest(Guid TenantId, Guid BusinessUnitId, Guid AccountId, string FirstName, string LastName, string? Email, string? Phone);
public sealed record UpdateContactRequest(Guid TenantId, Guid BusinessUnitId, string FirstName, string LastName, string? Email, string? Phone);
// Matches LeadResponse from CrmQueries.cs -- field names map via [JsonPropertyName]
// where the API's record component name (LeadId) differs from the Web DTO (Id).
// Session 3/4: expanded with new contact/context fields (all nullable for backward compat).
public sealed record LeadSummaryDto(
    [property: JsonPropertyName("leadId")] Guid Id,
    Guid BusinessUnitId,
    Guid? AccountId,
    Guid? ContactId,
    string Description,
    string Source,
    string Status,
    string? DisqualificationReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? QualifiedAt,
    // new fields (Sessions 1 + 3):
    string? FirstName = null,
    string? LastName = null,
    string? Email = null,
    string? Phone = null,
    string? Company = null,
    string? JobTitle = null,
    string? Country = null,
    string? City = null,
    string Priority = "Medium",
    decimal? EstimatedBudget = null,
    // Session 6 — qualification-stage fields:
    int? ReadinessScore = null,
    string? PurchaseLikelihood = null,
    // AI Platform Upgrade, Track A3 — AI Attributes pilot (Lead Fit Score).
    // Field names match LeadResponse's server-side names exactly — default
    // System.Text.Json binding, no [JsonPropertyName] needed.
    int? AiFitScore = null,
    string? AiFitScoreRationale = null,
    decimal? AiFitScoreConfidence = null,
    bool AiFitScoreIsStale = false,
    DateTimeOffset? AiFitScoreGeneratedAt = null,
    // Dashboard Money Made panel — appended last, optional, rule 5.24.
    // Server-confirmed real property (LeadResponse.CampaignResponseId,
    // CrmQueries.cs), just never surfaced on this client DTO before now.
    Guid? CampaignResponseId = null);

// Session 6 — flattened lead detail with joined Account + Contact fields.
// Used by the Lead detail/qualify screen (Session 7) in a single API call.
public sealed record LeadDetailDto(
    Guid LeadId,
    Guid BusinessUnitId,
    string? FirstName,
    string? LastName,
    string? Email,
    string? Phone,
    string? Company,
    string? JobTitle,
    string? Country,
    string? City,
    string Source,
    string Status,
    string Priority,
    int? ReadinessScore,
    string? PurchaseLikelihood,
    decimal? EstimatedBudget,
    DateTimeOffset CreatedAt,
    DateTimeOffset? QualifiedAt,
    Guid? AccountId,
    string? AccountName,
    string? AccountType,
    string? AccountWebsite,
    string? AccountBillingCity,
    string? AccountBillingCountry,
    Guid? ContactId,
    string? ContactFullName,
    string? ContactJobTitle,
    string? ContactEmail,
    string? ContactPhone,
    // AI Platform Upgrade, Track A3 — AI Attributes pilot (Lead Fit Score).
    int? AiFitScore = null,
    string? AiFitScoreRationale = null,
    decimal? AiFitScoreConfidence = null,
    bool AiFitScoreIsStale = false,
    DateTimeOffset? AiFitScoreGeneratedAt = null);


public sealed record UpdateLeadDetailsApiRequest(
    Guid TenantId, Guid BusinessUnitId,
    string? FirstName = null, string? LastName = null, string? Email = null,
    string? Phone = null, string? Company = null, string? JobTitle = null,
    decimal? EstimatedBudget = null);

// Session 6 — contact picker DTO. Active contacts with AccountName flattened
// server-side for the "Existing Contact" picker in the Create Lead dialog.
public sealed record ContactPickerDto(
    Guid ContactId,
    string FullName,
    Guid AccountId,
    string AccountName,
    string? Email,
    string? Phone,
    string? JobTitle,
    string? WhatsAppNumber = null);

// Session 6 — request body for PUT /api/crm/leads/{id}/qualification.
// tenantId is passed as [FromQuery] (matches rule 5.18 — non-route Guid).
public sealed record SetLeadQualificationDetailsRequest(
    Guid BusinessUnitId,
    int? ReadinessScore,
    string? PurchaseLikelihood,
    Guid? AccountId = null);

// Session 3/4: full contact + context fields. Description is constructed server-side
// from FirstName + LastName; existing callers that passed all positional args must update.
// Session 6: FirstName/LastName are nullable — in Existing Contact mode the UI sends
// a ContactId instead of name fields; the handler builds description from contact.FullName.
public sealed record CreateLeadRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Description,
    string Source,
    Guid? AccountId = null,
    Guid? ContactId = null,
    string? FirstName = null,
    string? LastName = null,
    string? Email = null,
    string? Phone = null,
    string? Company = null,
    string? JobTitle = null,
    string? Country = null,
    string? City = null,
    string Priority = "Medium",
    decimal? EstimatedBudget = null,
    string? WhatsAppNumber = null,
    bool WhatsAppOptIn = false);
public sealed record QualifyLeadRequest(Guid TenantId, Guid BusinessUnitId, Guid UserId, Guid? AccountId);
public sealed record DisqualifyLeadRequest(Guid TenantId, Guid BusinessUnitId, string Reason);
public sealed record OpportunitySummaryDto(
    Guid OpportunityId,
    string Title,
    string Status,
    DateTimeOffset? CreatedAt,
    decimal? EstimatedValue,
    string? Currency,
    Guid? AccountId = null,
    Guid? ContactId = null,
    DateTimeOffset? ExpectedCloseDate = null,
    Guid? LeadId = null);

// Session 4: expanded with optional value fields.
public sealed record CreateOpportunityRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid LeadId,
    Guid AccountId,
    string Title,
    decimal? EstimatedValue = null,
    string? Currency = null,
    DateTimeOffset? ExpectedCloseDate = null);
public sealed record AdvanceStageRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string NewStage,
    Guid? ChangedByUserId = null,
    string? ChangedByUserName = null);
public sealed record MarkWonRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string CloseReason = "RelationshipWon",
    string? CloseNotes = null,
    Guid? UserId = null,
    string? UserName = null);
public sealed record MarkLostRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string CloseReason = "Other",
    string? CloseNotes = null,
    Guid? UserId = null,
    string? UserName = null);

public sealed record ConvertLeadRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string OpportunityTitle,
    Guid? AccountId = null,
    string? Currency = null,
    // opportunity value fields (Session 4):
    decimal? EstimatedValue = null,
    DateTimeOffset? ExpectedCloseDate = null,
    bool CreateAccount = false,
    string? NewAccountName = null,
    string? NewAccountType = "Prospect",
    bool CreateContact = false,
    string? ContactFirstName = null,
    string? ContactLastName = null,
    string? ContactEmail = null,
    string? ContactPhone = null);

// ── CRM — Opportunity Stage Attachments ──────────────────────────────────────
// Mirrors AttachmentSummaryResponse from CrmQueries.cs.
// FileData bytes are intentionally absent — the list endpoint never returns them.
public sealed record AttachmentSummaryDto(
    Guid AttachmentId,
    Guid OpportunityId,
    string Stage,
    string FileName,
    string FileType,
    long FileSizeBytes,
    string? Description,
    Guid UploadedByUserId,
    string? UploadedByUserName,
    DateTimeOffset UploadedAt);

public sealed record OpportunityDetailDto(
    Guid OpportunityId,
    Guid BusinessUnitId,
    Guid? AccountId,
    Guid? ContactId,
    Guid LeadId,
    string Title,
    string Status,
    string? CloseReason,
    string? CloseNotes,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ClosedAt,
    decimal? EstimatedValue = null,
    string? Currency = null,
    DateTimeOffset? ExpectedCloseDate = null,
    Guid? AssignedToUserId = null, string? AssignedToUserName = null);

public sealed record OpportunityStageHistoryDto(
    Guid HistoryId,
    string FromStage,
    string ToStage,
    string? Reason,
    string? Notes,
    Guid? ChangedByUserId,
    string? ChangedByUserName,
    DateTimeOffset ChangedAt);
public sealed record AssignOpportunityRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid AssignedToUserId,
    string AssignedToUserName,
    Guid AssignedByUserId);

public sealed record StageProbabilityDto(
    string Stage,
    decimal ProbabilityPercent,
    bool IsApproved,
    Guid? BusinessUnitId,
    string Source);

public sealed record SetStageProbabilityRequest(
    Guid TenantId,
    string Stage,
    decimal ProbabilityPercent,
    bool IsApproved,
    Guid? BusinessUnitId = null,
    Guid? UpdatedByUserId = null);

public sealed record RecomputeStageProbabilitiesRequest(
    Guid TenantId,
    Guid? BusinessUnitId = null);

public sealed record RecomputeStageProbabilitiesResult(int UpdatedCount);

public sealed record UpdateOpportunityValueRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    decimal? EstimatedValue,
    string? Currency,
    DateTimeOffset? ExpectedCloseDate);

// ── FC-6/7 Forecast DTOs ─────────────────────────────────────────────────────

public sealed record ForecastDataQualityDto(
    int NoCloseDate, int NoCurrency, int UnassignedTerritory,
    int UnapprovedProbabilities, int MissingFxRate);

public sealed record ForecastGroupSummaryDto(
    string GroupKey, string GroupLabel,
    decimal? Closed, decimal? Commit, decimal? BestCase, decimal? Pipeline,
    decimal? WeightedPipeline, decimal? Quota, decimal? AttainmentPercent,
    decimal? Coverage, string? Currency);

public sealed record ForecastSummaryDto(
    Guid PeriodId, string GroupBy,
    IReadOnlyList<ForecastGroupSummaryDto> Groups,
    ForecastDataQualityDto DataQuality);

public sealed record ForecastLineDetailDto(
    Guid OpportunityId, string Category, string? ManagerCategoryOverride,
    string? StageAtSubmit, decimal? ProbabilityAtSubmit, decimal? ValueAtSubmit,
    string? CurrencyAtSubmit, decimal? ReportingAmountAtSubmit, bool IsSnapshot,
    Guid? TerritoryIdAtSubmit, Guid? OwnerUserIdAtSubmit);

public sealed record ForecastDetailDto(
    Guid SubmissionId, string Status, DateTimeOffset? SubmittedAt,
    int NoCloseDateCount, IReadOnlyList<ForecastLineDetailDto> Lines);

public sealed record ForecastHistoryItemDto(
    Guid SubmissionId, Guid SubmittedByUserId, string Status,
    DateTimeOffset? SubmittedAt, int LineCount);

public sealed record OpenPipelineLineDto(
    Guid OpportunityId, string OpportunityName, string CurrentStage,
    decimal? EstimatedValue, decimal? ProbabilityPercent, Guid BusinessUnitId);

public sealed record TenantOnlyRequest(Guid TenantId);

public sealed record EnsureForecastPeriodRequest(
    Guid TenantId, string PeriodType, DateOnly Start, DateOnly End);

public sealed record EnsureForecastPeriodResponse(Guid PeriodId);

public sealed record CreateDraftSubmissionRequest(
    Guid TenantId, Guid BusinessUnitId, Guid PeriodId, Guid SubmittedByUserId);

public sealed record CreateDraftSubmissionResponse(Guid SubmissionId);

public sealed record SetForecastLineCategoryRequest(Guid TenantId, string Category);

public sealed record OverrideForecastLineCategoryRequest(
    Guid TenantId, string Category, Guid OverriddenByUserId, string Reason);

// ── Sales ─────────────────────────────────────────────────────────────────────
public sealed record PipelineEntryDto(
    Guid Id,
    Guid OpportunityId,
    string Stage,
    decimal? EstimatedValue,
    decimal? WeightedValue,
    bool IsOpen,
    bool IsWon,
    bool IsLost,
    int? ReadinessScore = null,
    string? PurchaseLikelihood = null,
    string? OpportunityName = null,
    string? AccountName = null,
    decimal? ProbabilityPercent = null); 
public sealed record ForecastDto(string Stage, int OpportunityCount, decimal TotalWeightedValue);
public sealed record QuoteSummaryDto(Guid Id, string QuoteNumber, string Status, decimal TotalAmount, DateTimeOffset CreatedAt, Guid? OpportunityId = null);
public sealed record CreateQuoteRequest(Guid TenantId, Guid BusinessUnitId, Guid? OpportunityId,
    DateOnly ValidUntil, string? Notes = null, Guid? AccountId = null, Guid? ContactId = null,
    Guid? SalesRepUserId = null, Guid? PriceBookId = null);

public sealed record UpdateQuoteHeaderRequest(Guid TenantId, Guid BusinessUnitId, Guid? AccountId = null,
    Guid? ContactId = null, Guid? SalesRepUserId = null, decimal? AdditionalDiscountPercent = null,
    decimal? MarkupPercent = null);
public sealed record SetQuotePriceBookRequest(Guid TenantId, Guid BusinessUnitId, Guid PriceBookId);
public sealed record AddQuoteLineRequest(Guid TenantId, Guid BusinessUnitId, string Description, int Quantity, decimal UnitPrice, Guid? ProductId = null, Guid? PriceBookId = null);
public sealed record UpdateQuoteLineQuantityRequest(Guid TenantId, Guid BusinessUnitId, int Quantity);
public sealed record IssueQuoteRequest(Guid TenantId, Guid BusinessUnitId);
public sealed record ApproveQuoteRequest(Guid TenantId, Guid BusinessUnitId);
public sealed record CloneQuoteRequest(Guid TenantId, Guid BusinessUnitId, string? NewQuoteNumber = null);
public sealed record QuoteLineDto(Guid Id, string Description, int Quantity, decimal UnitPrice, Guid? ProductId,
                                    string? AppliedPricingMethod, decimal? ListUnitPrice,
                                    Guid? ParentQuoteLineId = null, Guid? QuoteLineGroupId = null);
public sealed record QuoteDetailDto(Guid Id, string QuoteNumber, string Status, decimal TotalAmount, decimal CustomerTotal,
    decimal TotalDiscountPercent, Guid? AccountId, Guid? ContactId, Guid? SalesRepUserId, decimal? AdditionalDiscountPercent,
    decimal? MarkupPercent, IReadOnlyList<QuoteLineDto> Lines, Guid? OpportunityId = null, string? Notes = null,
    DateOnly? ValidUntil = null, Guid? PriceBookId = null);
public sealed record AddBundleToQuoteRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid ProductBundleId,
    Guid PriceBookId,
    int Quantity,
    IReadOnlyList<Guid>? SelectedOptionalComponentIds = null,
    string? GroupName = null);
// ACTOR IDENTITY: ActorUserId/ActorDisplayName/ActorEmail must be populated
// by the calling Razor component from ITS OWN ICurrentUserContext (Web.Auth)
// — same pattern already used for TenantId/BusinessUnitId on this exact
// request. Do NOT resolve identity server-side; there is no Api-side
// equivalent of ICurrentUserContext in this codebase (confirmed — every
// implementation found is Blazor-host-only, backed by AuthenticationStateProvider).
public sealed record CreateProductRequest(Guid TenantId, Guid BusinessUnitId, string Name, string CurrencyCode,
                                        Guid ActorUserId, string ActorDisplayName, string ActorEmail,
                                        string? ProductCode = null, Guid? ProductFamilyId = null,
                                        string PricingMethod = "List", bool IsOptional = false, bool IsTaxable = true,
                                        string UnitOfMeasure = "Each", int? WarrantyMonths = null,
                                        Guid? ProductCategoryId = null);
public sealed record UpdateProductRequest(Guid TenantId, Guid BusinessUnitId, string Name, string CurrencyCode,
                                        string UnitOfMeasure, Guid ActorUserId, string ActorDisplayName, string ActorEmail,
                                        string? ProductCode = null,
                                        Guid? ProductFamilyId = null, int? WarrantyMonths = null,
                                        string? PricingMethod = null, decimal? DefaultQuantity = null,
                                        Guid? ProductCategoryId = null);
public sealed record CloneProductRequest(Guid TenantId, Guid BusinessUnitId, Guid ActorUserId,
                                        string ActorDisplayName, string ActorEmail, string? NewName = null);

// Session 2 additions — field names match the server's real DTOs exactly
// (see SalesQueries.cs). Learned this lesson the hard way with the old
// ProductSummaryDto/PriceBookSummaryDto shadow-DTO bug — every field here was
// copied verbatim from the server record, not re-typed from memory.
public sealed record ProductAttributeDto(
    Guid AttributeId, string AttributeName, string AttributeType, string? AttributeValue,
    bool IsPricingDimension, bool IsRequired, int SortOrder);
public sealed record ProductCostDto(
    Guid CostId, decimal MinQuantity, decimal? MaxQuantity, decimal UnitCost, int SortOrder);
//public sealed record ProductBundleComponentDto(
//    Guid ComponentId, Guid ComponentProductId, string ComponentProductName,
//    decimal DefaultQuantity, decimal? MinQuantity, decimal? MaxQuantity,
//    bool IsRequired, bool IsPriceRolledUp, int SortOrder);
public sealed record ProductBundleComponentDto(
    Guid ComponentId,
    Guid ComponentProductId,
    string ComponentProductName,
    decimal DefaultQuantity,
    bool IsRequired,
    bool IsPriceRolledUp,
    decimal? MinQuantity,
    decimal? MaxQuantity,
    int SortOrder)
{
    // if DefaultQuantity/IsRequired/IsPriceRolledUp were positional-record params,
    // they're already init-only by default — override with plain get/set:
    public decimal DefaultQuantity { get; set; } = DefaultQuantity;
    public bool IsRequired { get; set; } = IsRequired;
    public bool IsPriceRolledUp { get; set; } = IsPriceRolledUp;
}
public sealed record ProductBundleDetailDto(
    Guid BundleId, string Name, string RollUpPricingBehavior,
    IReadOnlyList<ProductBundleComponentDto> Components);
public sealed record ProductDetailDto(
    Guid ProductId, string Name, string? ProductCode, bool IsActive, string PricingMethod,
    bool IsPricingMethodEditable,
    Guid? ProductFamilyId, string CurrencyCode, string UnitOfMeasure, int? WarrantyMonths,
    int Version, Guid CreatedByUserId, DateTimeOffset CreatedAt,
    Guid? LastModifiedByUserId, DateTimeOffset? LastModifiedAt,
    IReadOnlyList<ProductAttributeDto> Attributes, IReadOnlyList<ProductCostDto> CostTiers,
    ProductBundleDetailDto? Bundle,
    // NEW trailing fields:
    string LifecycleStatus = "Active",
    IReadOnlyList<TagDto>? Tags = null,
    Guid? ProductCategoryId = null,
    string? CategoryPath = null);

public sealed record ProductBundleComponentInput(
    Guid ComponentProductId, decimal DefaultQuantity = 1.0m, decimal? MinQuantity = null,
    decimal? MaxQuantity = null, bool IsRequired = true, bool IsPriceRolledUp = true);
public sealed record CreateProductBundleRequest(
    Guid TenantId, Guid BusinessUnitId, string Name, Guid ActorUserId,
    string ActorDisplayName, string ActorEmail,
    IReadOnlyList<ProductBundleComponentInput> Components, string RollUpPricingBehavior = "Sum");

// =============================================================================
// NEW — Product Categories, Tags, Lifecycle, Bundle-component CRUD.
// ProductSummaryDto/ProductDetailDto extended with TRAILING optional fields
// only (rule 5.24 pattern) so nothing that already constructs these records
// positionally elsewhere (e.g. PriceBooks.razor's product picker) breaks.
// =============================================================================

public sealed record ProductCategoryDto(
    Guid ProductCategoryId, string Name, Guid? ParentCategoryId, string Path, int Depth,
    int SortOrder, bool IsActive);

public sealed record CreateProductCategoryRequest(
    Guid TenantId, string Name, Guid? ParentCategoryId = null, int SortOrder = 0);

public sealed record DeactivateProductCategoryRequest(Guid TenantId);

public sealed record TagDto(Guid TagId, string Name);

public sealed record CreateTagRequest(Guid TenantId, string Name);

public sealed record AddProductTagRequest(Guid TenantId, Guid TagId);

public sealed record TransitionProductLifecycleRequest(
    Guid TenantId, Guid BusinessUnitId, string NextStatus);

public sealed record AddBundleComponentRequest(
    Guid TenantId, Guid BusinessUnitId, Guid ActorUserId, string ActorDisplayName, string ActorEmail,
    ProductBundleComponentInput Component);

public sealed record UpdateBundleComponentRequest(
    Guid TenantId, Guid BusinessUnitId, Guid ActorUserId, string ActorDisplayName, string ActorEmail,
    decimal DefaultQuantity, decimal? MinQuantity, decimal? MaxQuantity,
    bool IsRequired, bool IsPriceRolledUp);
public sealed record MoveBundleComponentRequest(Guid TenantId, Guid BusinessUnitId, int Direction);
public sealed record BundleComponentMutationResult(Guid ComponentId, int RecalculatedPriceBookEntryCount);
public sealed record ProductPriceBookEntryDto(Guid PriceBookId, string PriceBookName, Guid? BusinessUnitId, decimal UnitPrice, string CurrencyCode);
public sealed record ProductPriceRuleDto(Guid PriceRuleId, string Name, Guid? BusinessUnitId, decimal DiscountPercent, int Priority, bool IsActive);
public sealed record AuditEntrySummaryDto(Guid AuditEntryId, string Action, Guid ActorUserId, string ActorDisplayName,
                                          string ActorEmail, string? DetailsJson, DateTimeOffset OccurredAt);
public sealed record ProductLifecycleRequest(Guid TenantId, Guid BusinessUnitId);
public sealed record CreateProductFamilyRequest(Guid TenantId, string Name, string? Description = null, int SortOrder = 0);
public sealed record UnitOfMeasureDto(Guid UnitOfMeasureId, string Name, string? Description, bool IsActive, int SortOrder);
public sealed record CreateUnitOfMeasureRequest(Guid TenantId, string Name, string? Description, int SortOrder);
public sealed record ProductSummaryDto([property: JsonPropertyName("Id")] Guid ProductId,
                                string Name, string? ProductCode, bool IsActive, string PricingMethod, Guid? ProductFamilyId,
                                string LifecycleStatus = "Active", string? CategoryPath = null, bool IsBundleParent = false);
public sealed record ProductFamilyDto(Guid ProductFamilyId, string Name, string? Description, bool IsActive, int SortOrder);
public sealed record CreatePriceBookRequest(Guid TenantId, string Name, DateOnly EffectiveFrom, Guid? BusinessUnitId = null, DateOnly? EffectiveTo = null);

public sealed record PriceBookSummaryDto(Guid PriceBookId, string Name, Guid? BusinessUnitId, bool IsActive, int EntryCount, DateTimeOffset EffectiveFrom, DateTimeOffset? EffectiveTo = null);
public sealed record PriceBookEntryDto(Guid EntryId, Guid ProductId, string ProductName, string? ProductCode,
                                        decimal UnitPrice, string CurrencyCode)
{
    // Same reason as ProductBundleComponentDto above — positional-record
    // params are init-only by default; the new inline-edit grid on
    // PriceBookDetail.razor needs @bind-Value two-way binding on these two.
    public decimal UnitPrice { get; set; } = UnitPrice;
    public string CurrencyCode { get; set; } = CurrencyCode;
}
public sealed record AddPriceBookEntryRequest(Guid TenantId, Guid ProductId, decimal UnitPrice, string CurrencyCode);
public sealed record UpdatePriceBookEntryRequest(Guid TenantId, decimal UnitPrice, string CurrencyCode);
public sealed record CreatePriceRuleRequest(Guid TenantId, string Name, decimal DiscountPercent, Guid? BusinessUnitId = null, int Priority = 0);
public sealed record AddPriceRuleConditionRequest(Guid TenantId, string FieldName, string Operator, string Value);
public sealed record CreateDiscountScheduleRequest(Guid TenantId, string Name, Guid? BusinessUnitId = null, DateTimeOffset? EffectiveFrom = null, DateTimeOffset? EffectiveTo = null);
public sealed record AddDiscountScheduleTierRequest(Guid TenantId, decimal MinQuantity, decimal? MaxQuantity, decimal DiscountPercent);
public sealed record SalesMethodDto(Guid Id, string Name, bool IsActive, int StageCount);
public sealed record CreateSalesMethodRequest(Guid TenantId, Guid BusinessUnitId, string Name);
public sealed record SalesTerritoryDto(Guid Id, string Name, string TerritoryType, bool IsActive, int RepCount);
public sealed record CreateTerritoryRequest(Guid TenantId, Guid BusinessUnitId, string Name, string TerritoryType);
public sealed record AssignRepresentativeRequest(Guid TenantId, Guid BusinessUnitId, Guid UserId, string FullName, string? Email);
public sealed record UpdatePipelineStageRequest(Guid TenantId, Guid BusinessUnitId, string StageName,
                                                         decimal ProbabilityPercent, decimal EstimatedValue);
public sealed record TerritoryAccountAssignmentDto(
    Guid Id, Guid TerritoryId, Guid AccountId, DateOnly EffectiveFrom, DateOnly? EffectiveTo);

public sealed record AssignAccountToTerritoryRequest(
    Guid TenantId, Guid AccountId, DateOnly EffectiveFrom, Guid? UpdatedByUserId = null);

public sealed record EndTerritoryAssignmentRequest(
    Guid TenantId, DateOnly EffectiveTo, Guid? UpdatedByUserId = null);

public sealed record SalesQuotaDto(
    Guid Id, string SubjectType, Guid SubjectId, string PeriodType,
    DateOnly PeriodStart, string Currency, decimal Amount);

public sealed record SetSalesQuotaRequest(
    Guid TenantId, string SubjectType, Guid SubjectId, string PeriodType,
    DateOnly PeriodStart, string Currency, decimal Amount, Guid? UpdatedByUserId = null);

public sealed record QuotaMismatchWarningDto(
    Guid TerritoryId, decimal TerritoryQuotaAmount, decimal SumOfRepQuotaAmounts, string Currency);

// ── Security — paged result wrapper ──────────────────────────────────────────
public sealed record PagedResultDto<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize)
{
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasNextPage => Page < TotalPages;
    public bool HasPreviousPage => Page > 1;
}

// ── Security — User DTOs ──────────────────────────────────────────────────────
public sealed record UserSummaryDto(
    Guid UserId, string Email, string FullName, bool IsActive,
    DateTimeOffset CreatedAt, int RoleCount);

public sealed record UserDetailDto(
    Guid UserId,
    Guid TenantId,
    string Email,
    string FullName,
    bool IsActive,
    DateTimeOffset CreatedAt,
    IReadOnlyList<UserRoleAssignmentDto> RoleAssignments,
    IReadOnlyList<UserDataAccessPolicyDto> DataAccessPolicies);

// v8 — Global Roles (ADR-007 replaced). BusinessUnitId removed.
// RevokedAt/RevokedBy added for soft-delete audit trail (Issue #45).
// Must match UserRoleAssignmentDto in UsersCommandsAndQueries.cs exactly.
public sealed record UserRoleAssignmentDto(
    Guid AssignmentId,
    Guid RoleId,
    string RoleName,
    string ContextName,
    DateTimeOffset AssignedAt,
    DateTimeOffset? RevokedAt,
    Guid? RevokedBy,
    string? RevokedByName = null);


// v8 — BusinessUnitId (single) replaced with AllowedBusinessUnitIds list.
// Must mirror UserDataAccessPolicyDto in UsersCommandsAndQueries.cs exactly.
public sealed record UserDataAccessPolicyDto(
    Guid DataAccessPolicyId,
    string PolicyName,
    IReadOnlyList<Guid> AllowedBusinessUnitIds,
    DateTimeOffset AssignedAt);

public sealed record ApplicationRoleDto(
    Guid RoleId, string Name, string Description, string ContextName,
    bool IsSystemRole, IReadOnlyList<string> Permissions);

// v8 — ContextName added; must mirror DataAccessPolicyDto in UsersCommandsAndQueries.cs exactly.
public sealed record DataAccessPolicyDto(
    Guid PolicyId,
    string Name,
    string ContextName,
    IReadOnlyList<Guid> AllowedBusinessUnitIds,
    IReadOnlyList<Guid> AllowedLegalEntityIds);

// ── Security — Request records ────────────────────────────────────────────────
// Named without "Api" suffix — these are the ApiClient-side contracts,
// parallel to SecurityEndpoints.cs Api-suffix records on the server side.

public sealed record CreateUserApiRequest(Guid TenantId, string Email, string FullName, string Password);

/// <summary>
/// Session 6 — response for POST /api/security/users. UserId is always
/// populated (creation always succeeds). ApproachingOrOverUserLimit /
/// UserLimitWarning are non-null only when the tenant has MaxUsers configured
/// and the new total meets or exceeds it — soft-warn only, never blocking.
/// </summary>
public sealed record CreateUserResponseDto(
    Guid UserId,
    bool ApproachingOrOverUserLimit,
    string? UserLimitWarning);
public sealed record UpdateUserFullNameRequest(Guid TenantId, string NewFullName);
public sealed record UpdateThemePreferenceRequest(Guid TenantId, Guid RequestingUserId, string? Theme);
public sealed record DeactivateUserRequest(Guid TenantId, Guid RequestingUserId);
public sealed record ReactivateUserRequest(Guid TenantId);
public sealed record ResetUserPasswordRequest(Guid TenantId, string NewPassword);



/// <summary>Sent as body to POST /api/security/users/{userId}/roles.</summary>
// v8 — BusinessUnitId removed. Roles are tenant-global (ADR-007 replaced).
public sealed record AssignRoleToUserRequest(Guid TenantId, Guid RoleId);

public sealed record AssignDataAccessPolicyToUserRequest(Guid UserId, Guid PolicyId, Guid TenantId);
public sealed record RevokeDataAccessPolicyFromUserRequest(Guid UserId, Guid PolicyId, Guid TenantId);

public sealed record CreateDataAccessPolicyRequest(
    Guid TenantId, string Name,
    List<Guid>? AllowedBusinessUnitIds = null,
    List<Guid>? AllowedLegalEntityIds = null);

public sealed record UpdateDataAccessPolicyRequest(
    Guid TenantId, Guid PolicyId, string Name,
    List<Guid>? AllowedBusinessUnitIds = null,
    List<Guid>? AllowedLegalEntityIds = null);

public sealed record CreateApplicationRoleRequest(
    Guid TenantId, string Name, string ContextName,
    string? Description = null, bool IsSystemRole = false,
    List<string>? Permissions = null);

public sealed record AssignableUserDto(Guid UserId, string FullName, string Email);

// ── Campaign ──────────────────────────────────────────────────────────────────
public sealed record CampaignSegmentDto(Guid Id, string Name, string Description, string SourceType,
    string ExternalReferenceId, bool IsArchived, DateTimeOffset CreatedAt);
public sealed record CreateCampaignSegmentRequest(Guid TenantId, Guid BusinessUnitId, string Name,
    string Description, int SourceType, string ExternalReferenceId);
public sealed record SingleSendCampaignDto(Guid Id, string Name, string Status, bool IsAbTest,
    Guid SegmentId, DateTimeOffset? ScheduledAt, string? WinningLabel, DateTimeOffset CreatedAt, decimal? BudgetAmount = null, string? BudgetCurrency = null);
public sealed record CreateSingleSendCampaignRequest(
    Guid TenantId, Guid BusinessUnitId, string Name, Guid SegmentId,
    string VariantATemplateId, decimal VariantASplitRatio, string VariantALabel,
    string Channel = "Email",
    string? WhatsAppTemplateName = null,
    string? WhatsAppTemplateLanguageCode = null,
    List<string>? WhatsAppTemplateBodyParameters = null);
public sealed record CreateAbTestCampaignRequest(Guid TenantId, Guid BusinessUnitId, string Name, Guid SegmentId,
    string VariantATemplateId, decimal VariantASplitRatio, string VariantALabel, string VariantBTemplateId,
    decimal VariantBSplitRatio, string VariantBLabel);
public sealed record ScheduleCampaignRequest(Guid TenantId, Guid BusinessUnitId, DateTimeOffset ScheduledAt);
public sealed record SelectWinningVariantRequest(Guid TenantId, Guid BusinessUnitId, string WinningLabel);
public sealed record WorkflowCampaignDto(Guid Id, string Name, string Description, string Status, Guid SegmentId,
    int StepCount, DateTimeOffset CreatedAt,
    decimal? BudgetAmount = null, string? BudgetCurrency = null);
public sealed record CreateWorkflowCampaignRequest(Guid TenantId, Guid BusinessUnitId, string Name, string Description,
    Guid SegmentId, decimal? BudgetAmount, string? BudgetCurrency);
public sealed record AddWorkflowStepRequest(Guid TenantId, Guid BusinessUnitId, Guid CampaignId, int Order,
                                            string Label, int ActionType, string? ActionData = null);
public sealed record RemoveWorkflowStepRequest(Guid TenantId, Guid BusinessUnitId, Guid CampaignId, Guid StepId);
public sealed record AddWorkflowTransitionRequest(Guid TenantId, Guid BusinessUnitId, Guid CampaignId, Guid FromStepId, Guid ToStepId, int ConditionType);
public sealed record ActivateWorkflowCampaignRequest(Guid TenantId, Guid BusinessUnitId, Guid CampaignId);
public sealed record ResumeWorkflowCampaignRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId);

public sealed record EnrollmentDto(Guid Id, Guid ContactId, string Status, DateTimeOffset EnrolledAt, DateTimeOffset? CompletedAt, Guid? CurrentStepId);
public sealed record EnrollContactRequest(Guid TenantId, Guid BusinessUnitId, Guid WorkflowCampaignId, Guid ContactId, string? ContactEmail = null);
public sealed record ExitEnrollmentRequest(Guid TenantId, Guid BusinessUnitId, Guid CampaignEnrollmentId, string Reason);
public sealed record CampaignResponseDto(Guid Id, Guid ContactId, Guid CampaignId, string ResponseType, string? Notes, DateTimeOffset RecordedAt);
public sealed record RecordCampaignResponseRequest(Guid TenantId, Guid BusinessUnitId, Guid CampaignId, Guid ContactId, int ResponseType, string? Notes, string? CampaignName = null);
public sealed record WorkflowStepDto(Guid StepId, int Order, string Label, string ActionType);
public sealed record StepTransitionDto(Guid TransitionId, Guid FromStepId, Guid ToStepId, string ConditionType);
public sealed record WorkflowCampaignDetailDto(Guid Id, string Name, string? Description, string Status,
                                            int StepCount, DateTimeOffset CreatedAt, IReadOnlyList<WorkflowStepDto> Steps,
                                            IReadOnlyList<StepTransitionDto> Transitions);
public sealed record AdvanceEnrollmentStepRequest(Guid TenantId, Guid BusinessUnitId, Guid EnrollmentId, Guid NextStepId);

public sealed record CampaignSendStatusDto(int Total, int Queued, int Sent, int Failed);

public sealed record CampaignPerformanceDto(
    Guid CampaignId, string CampaignName, string Status, string Channel, bool IsAbTest,
    bool TrackingApplicable, int RecipientCount, int SentCount, int FailedCount, int QueuedCount,
    int DeliveredCount, int UniqueOpenCount, int UniqueClickCount, int TotalClickCount,
    int BouncedCount, int ComplainedCount, decimal OpenRate, decimal ClickRate,
    decimal BounceRate, decimal ComplaintRate,
    IReadOnlyList<CampaignRecipientRowDto> Rows,
    IReadOnlyList<CampaignTopLinkDto> TopLinks,
    IReadOnlyList<CampaignVariantPerformanceDto>? Variants);

public sealed record CampaignRecipientRowDto(
    Guid ContactId, string? Email, string? VariantLabel, string Status,
    DateTimeOffset? SentAt, DateTimeOffset? DeliveredAt, DateTimeOffset? OpenedAt, int OpenCount,
    DateTimeOffset? ClickedAt, int ClickCount, string? LastClickUrl,
    DateTimeOffset? BouncedAt, string? BounceReason, string? ErrorMessage);

public sealed record CampaignTopLinkDto(string LinkUrl, int ClickCount);

public sealed record CampaignVariantPerformanceDto(
    string VariantLabel, int SentCount, int UniqueOpenCount, int UniqueClickCount,
    decimal OpenRate, decimal ClickRate);

/// <summary>Full detail DTO for a single send campaign (used by detail screen).</summary>
public sealed record SingleSendCampaignDetailDto(
    Guid Id,
    string Name,
    string Status,
    bool IsAbTest,
    Guid SegmentId,
    string? SegmentName,
    DateTime? ScheduledAt,
    DateTime CreatedAt,
    // Variant A
    string VariantATemplateId,
    string VariantALabel,
    decimal VariantASplitRatio,
    // Variant B (null for Standard campaigns)
    string? VariantBTemplateId,
    string? VariantBLabel,
    decimal? VariantBSplitRatio,
    // Channel / WhatsApp — added so the detail screen can show what's actually configured
    string Channel = "Email",
    string? WhatsAppTemplateName = null,
    string? WhatsAppTemplateLanguageCode = null,
    IReadOnlyList<string>? WhatsAppTemplateBodyParameters = null);

public sealed record SdrNotificationDto(
    Guid SdrNotificationId, Guid ContactId, string Message, DateTimeOffset CreatedAt, bool IsRead);

public sealed record MarkSdrNotificationReadRequest(Guid TenantId, Guid BusinessUnitId, Guid UserId);

// ── New request records ───────────────────────────────────────────────────────

public sealed record WhatsAppTemplateDto(string TemplateId, string Name, string Category, string Language, string Status);

public sealed record WhatsAppTemplatePageDto(
    IReadOnlyList<WhatsAppTemplateDto> Items, string? NextCursor, string? PreviousCursor)
{
    public bool HasNextPage => NextCursor is not null;
    public bool HasPreviousPage => PreviousCursor is not null;
}

public sealed record ScheduleSingleSendCampaignRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId,
    DateTime ScheduledAt);

public sealed record CancelSingleSendCampaignRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId);

public sealed record DeleteSingleSendCampaignRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId);

public sealed record UpdateSingleSendCampaignRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId,
    string Name,
    DateTime? ScheduledAt);

public sealed record PauseWorkflowCampaignRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId);

public sealed record DeleteWorkflowCampaignRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid CampaignId);

public sealed record RenameCampaignSegmentRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SegmentId,
    string Name);

public sealed record ArchiveCampaignSegmentRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SegmentId);

public sealed record UnarchiveCampaignSegmentRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    Guid SegmentId);

public sealed record EmailTemplateDto(Guid Id, string Name, string Subject, bool IsArchived, DateTimeOffset CreatedAt);

public sealed record EmailTemplateDetailDto(
    Guid Id, string Name, string Subject, string HtmlBody,
    string? PlainTextFallback, bool IsArchived, DateTimeOffset CreatedAt);

public sealed record CreateEmailTemplateRequest(
    Guid TenantId, Guid BusinessUnitId, string Name, string Subject,
    string HtmlBody, string? PlainTextFallback = null);

public sealed record UpdateEmailTemplateRequest(
    Guid TenantId, Guid BusinessUnitId, string Name, string Subject,
    string HtmlBody, string? PlainTextFallback);

public sealed record SimpleCampaignRequest(Guid TenantId, Guid BusinessUnitId);

public sealed record SegmentMemberDto(Guid ContactId, DateTimeOffset AddedAt, string? WhatsAppNumber = null);
public sealed record AddSegmentMembersRequest(
    Guid TenantId, Guid BusinessUnitId, IReadOnlyList<SegmentMemberInput> Members);
public sealed record SegmentMemberInput(Guid ContactId, string? Email, string? WhatsAppNumber = null);

// ── AI Workflow (AG3/AG4) ────────────────────────────────────────────────
public sealed record AiWorkflowStepDto(int SequenceOrder, string ToolName, string ArgsJson, string Rationale, string Status);
public sealed record AiWorkflowRunDto(
    Guid RunId, string Goal, string Status, Guid RequestedByUserId, DateTimeOffset CreatedAt,
    IReadOnlyList<string> DroppedStepWarnings, IReadOnlyList<AiWorkflowStepDto> Steps);

public sealed record CreateAiWorkflowDraftRequest(
    Guid TenantId, string TenantSlug, Guid BusinessUnitId, Guid RequestedByUserId,
    IReadOnlyList<string> RequestedByUserRoles, string? BearerToken, string Goal);
public sealed record ApproveAiWorkflowRunRequest(
    Guid TenantId, string TenantSlug, Guid BusinessUnitId, Guid ApprovedByUserId, IReadOnlyList<string> ApprovedByUserRoles);
public sealed record RejectAiWorkflowRunRequest(Guid TenantId, string TenantSlug, Guid BusinessUnitId, string Reason);
public sealed record AiWorkflowRunSummaryDto(Guid RunId, string Goal, string Status, DateTimeOffset CreatedAt, int StepCount);

// ── Activity Log (ACT-6) ─────────────────────────────────────────────────────
public sealed record ActivityDto(
    Guid ActivityId,
    Guid BusinessUnitId,
    string RelatedEntityType,
    Guid RelatedEntityId,
    string Type,
    string Status,
    string Subject,
    string? Description,
    DateTimeOffset? DueAt,
    DateTimeOffset? OccurredAt,
    int? DurationMinutes,
    Guid AssignedToUserId,
    Guid CreatedByUserId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);

public sealed record CompleteActivityRequest(Guid TenantId, Guid BusinessUnitId, Guid CompletedByUserId);

// ── WhatsApp — Unmatched message review queue ────────────────────────────────
public sealed record UnmatchedMessageDto(
    Guid Id, string FromNumber, string MessageBody, string Reason,
    int CandidateCount, DateTimeOffset ReceivedAt);

public sealed record ResolveUnmatchedMessageRequest(
    Guid TenantId, string RelatedEntityType, Guid RelatedEntityId,
    Guid BusinessUnitId, Guid ResolvedByUserId);

public sealed record DismissUnmatchedMessageRequest(Guid TenantId, Guid DismissedByUserId);

public sealed record CreateTaskRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, DateTimeOffset DueAt,
    Guid AssignedToUserId, Guid CreatedByUserId);

public sealed record LogCallRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, DateTimeOffset OccurredAt,
    int? DurationMinutes, Guid CreatedByUserId);

public sealed record ScheduleCallRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, DateTimeOffset ScheduledAt,
    Guid AssignedToUserId, Guid CreatedByUserId);

public sealed record LogMeetingRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, DateTimeOffset OccurredAt,
    int? DurationMinutes, Guid CreatedByUserId);

public sealed record CreateNoteRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string Subject, string? Description, Guid CreatedByUserId);

public sealed record RescheduleActivityRequest(Guid TenantId, Guid BusinessUnitId, DateTimeOffset NewDueAt);

public sealed record ActivityResponse(
    Guid ActivityId, string RelatedEntityType, Guid RelatedEntityId,
    string Type, string Status, string Subject, string? Description,
    DateTimeOffset? DueAt, DateTimeOffset? OccurredAt, int? DurationMinutes,
    Guid AssignedToUserId, Guid CreatedByUserId, DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    string? WhatsAppNumber = null,
    string? Direction = null,
    string? DeliveryStatus = null,
    // WA-3 — appended last, optional/nullable (rule 5.24). Server's
    // ActivityResponse.FromDomain (ActivityQueries.cs) now includes this;
    // was previously the only WA-3 field missing from this client DTO.
    string? WhatsAppProviderMessageId = null);
public sealed record SendWhatsAppMessageRequest(
    Guid TenantId, Guid BusinessUnitId, string RelatedEntityType, Guid RelatedEntityId,
    string ToPhoneE164, string Body, Guid SentByUserId);
public sealed record DuplicateCandidateResponse(
    Guid EntityId1, Guid EntityId2, string EntityType, string MatchReason,
    string Entity1Display, string Entity2Display);

public sealed record MergeAccountsApiRequest(
    Guid TenantId, Guid BusinessUnitId, Guid SurvivorAccountId, Guid LoserAccountId,
    string ResolvedName, string ResolvedIndustry,
    string? ResolvedWebsite, string? ResolvedBillingCity, string? ResolvedBillingCountry, string? ResolvedEmail, string? ResolvedPhone);

public sealed record MergeContactsApiRequest(
    Guid TenantId, Guid BusinessUnitId, Guid SurvivorContactId, Guid LoserContactId,
    string ResolvedFirstName, string ResolvedLastName,
    string? ResolvedJobTitle, string? ResolvedEmail, string? ResolvedPhone);