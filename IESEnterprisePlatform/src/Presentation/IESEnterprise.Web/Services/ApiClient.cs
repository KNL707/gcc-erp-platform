using IESEnterprise.SecurityAndAccess.Application.Commands;
using IESEnterprise.Web.Auth;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IESEnterprise.Web.Services;

/// <summary>
/// HTTP client wrapper for all API calls from the Web Blazor app.
/// Blazor screens inject ApiClient — never IMediator directly.
///
/// TenantSlugAccessor is injected here (same DI scope as the Blazor component)
/// and the X-Tenant-Slug header is attached per-request in the private helpers.
/// This avoids the IHttpClientFactory scoping problem where DelegatingHandlers
/// are resolved from the root provider and cannot access circuit-scoped services.
/// </summary>
public sealed class ApiClient
{
    private readonly HttpClient _http;
    private readonly TenantSlugAccessor _slugAccessor;
    private readonly BearerTokenAccessor _tokenAccessor;

    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public ApiClient(IHttpClientFactory factory, TenantSlugAccessor slugAccessor, BearerTokenAccessor tokenAccessor)
    {
        _http = factory.CreateClient("api");
        _slugAccessor = slugAccessor;
        _tokenAccessor = tokenAccessor;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Attaches X-Tenant-Slug and Authorization: Bearer headers to every request.
    /// Both values are populated by BlazorCurrentUserContext.InitialiseAsync()
    /// before the first ApiClient call in any Blazor screen.
    /// </summary>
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

    private async Task<T?> GetAsync<T>(string url, CancellationToken ct = default)
        where T : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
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
        response.EnsureSuccessStatusCode();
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
        response.EnsureSuccessStatusCode();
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
        response.EnsureSuccessStatusCode();
    }

    private async Task DeleteAsync(string url, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, url);
        AddTenantHeader(request);
        var response = await _http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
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

    public Task<Guid> CreateEnterpriseAsync(CreateEnterpriseRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateEnterpriseRequest, Guid>("/api/enterprise/enterprises", request, ct);

    // ── Division ────────────────────────────────────────────────────────────
    public Task<Guid> CreateDivisionAsync(CreateDivisionRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateDivisionRequest, Guid>("/api/enterprise/divisions/create", request, ct);

    public Task ActivateDivisionAsync(ActivateDivisionRequest request, CancellationToken ct = default) =>
        PostAsync("/api/enterprise/divisions/activate", request, ct);

    public Task DeactivateDivisionAsync(DeactivateDivisionRequest request, CancellationToken ct = default) =>
        PostAsync("/api/enterprise/divisions/deactivate", request, ct);

    public Task<IReadOnlyList<DivisionDto>?> GetDivisionsByEnterpriseAsync(
        Guid enterpriseId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<DivisionDto>>($"/api/enterprise/{enterpriseId}/divisions", ct);

    // ── Business Units ──────────────────────────────────────────────────────
    public Task<Guid> CreateBusinessUnitAsync(CreateBusinessUnitRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateBusinessUnitRequest, Guid>("/api/enterprise/business-units/create", request, ct);

    public Task DeactivateBusinessUnitAsync(DeactivateBusinessUnitRequest request, CancellationToken ct = default) =>
        PostAsync("/api/enterprise/business-units/deactivate", request, ct);

    public Task<IReadOnlyList<BusinessUnitDto>?> GetBusinessUnitsByDivisionAsync(
        Guid divisionId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<BusinessUnitDto>>($"/api/enterprise/divisions/{divisionId}/business-units", ct);

    // ── Legal Entity ────────────────────────────────────────────────────────
    public Task<Guid> CreateLegalEntityAsync(CreateLegalEntityRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateLegalEntityRequest, Guid>("/api/enterprise/legal-entities/create", request, ct);

    public Task<IReadOnlyList<LegalEntityDto>?> GetLegalEntitiesByEnterpriseAsync(
        Guid enterpriseId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<LegalEntityDto>>($"/api/enterprise/{enterpriseId}/legal-entities", ct);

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

    public Task DeactivateAccountAsync(Guid tenantId, Guid businessUnitId, Guid id,
        CancellationToken ct = default) =>
        PutAsync($"/api/crm/accounts/{id}/deactivate",
            new DeactivateAccountApiRequest(tenantId, businessUnitId), ct);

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
            new CreateContactApiRequest(tenantId, businessUnitId, request.FirstName,
                request.LastName, request.JobTitle, request.Email, request.Phone, request.IsPrimary), ct);

    public Task UpdateContactAsync(Guid tenantId, Guid businessUnitId, Guid id,
        UpdateContactApiRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/contacts/{id}",
            new UpdateContactApiRequest(tenantId, businessUnitId, request.FirstName,
                request.LastName, request.JobTitle, request.Email, request.Phone), ct);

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
        Guid tenantId, Guid businessUnitId, string? status = null, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()),
            ("status", status));
        return GetAsync<IReadOnlyList<LeadSummaryDto>>($"/api/crm/leads{qs}", ct);
    }

    public Task<Guid> CreateLeadAsync(CreateLeadRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateLeadRequest, Guid>("/api/crm/leads", request, ct);

    public Task QualifyLeadAsync(Guid id, QualifyLeadRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/leads/{id}/qualify", request, ct);

    public Task DisqualifyLeadAsync(Guid id, DisqualifyLeadRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/leads/{id}/disqualify", request, ct);

    public Task ConvertLeadAsync(Guid id, ConvertLeadRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/leads/{id}/convert", request, ct);

    // =========================================================================
    // CRM — Opportunities
    // =========================================================================

    public Task<IReadOnlyList<OpportunitySummaryDto>?> ListOpportunitiesAsync(
        Guid tenantId, Guid businessUnitId, string? status = null, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()),
            ("status", status));
        return GetAsync<IReadOnlyList<OpportunitySummaryDto>>($"/api/crm/opportunities{qs}", ct);
    }

    public Task<Guid> CreateOpportunityAsync(CreateOpportunityRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateOpportunityRequest, Guid>("/api/crm/opportunities", request, ct);

    public Task AdvanceStageAsync(Guid id, AdvanceStageRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/opportunities/{id}/advance", request, ct);

    public Task MarkWonAsync(Guid id, MarkWonRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/opportunities/{id}/won", request, ct);

    public Task MarkLostAsync(Guid id, MarkLostRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/opportunities/{id}/lost", request, ct);

    // =========================================================================
    // SALES — Pipeline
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

    public Task AddQuoteLineAsync(Guid id, AddQuoteLineRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/sales/quotes/{id}/lines", request, ct);

    public Task IssueQuoteAsync(Guid id, IssueQuoteRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/quotes/{id}/issue", request, ct);

    public Task ApproveQuoteAsync(Guid id, ApproveQuoteRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/quotes/{id}/approve", request, ct);

    // =========================================================================
    // SALES — Price Lists
    // =========================================================================

    public Task<IReadOnlyList<PriceListSummaryDto>?> ListPriceListsAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<PriceListSummaryDto>>($"/api/sales/price-lists{qs}", ct);
    }

    public Task<Guid> CreatePriceListAsync(CreatePriceListRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreatePriceListRequest, Guid>("/api/sales/price-lists", request, ct);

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

    public Task<IReadOnlyList<CampaignSegmentDto>?> ListCampaignSegmentsAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
        => ListSegmentsAsync(tenantId, businessUnitId, ct);

    public Task<Guid> CreateSegmentAsync(CreateCampaignSegmentRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateCampaignSegmentRequest, Guid>("/api/campaigns/segments", request, ct);

    public Task ArchiveSegmentAsync(Guid id, ArchiveCampaignSegmentRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/campaigns/segments/{id}/archive", request, ct);

    public Task<Guid> CreateCampaignSegmentAsync(CreateCampaignSegmentRequest request, CancellationToken ct = default)
        => CreateSegmentAsync(request, ct);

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

    public Task<Guid> AddWorkflowStepAsync(Guid id, AddWorkflowStepRequest request, CancellationToken ct = default) =>
        PostStructAsync<AddWorkflowStepRequest, Guid>($"/api/campaigns/workflows/{id}/steps", request, ct);

    public Task AddWorkflowTransitionAsync(Guid id, AddWorkflowTransitionRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/campaigns/workflows/{id}/transitions", request, ct);

    public Task ActivateWorkflowAsync(Guid id, ActivateWorkflowCampaignRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/campaigns/workflows/{id}/activate", request, ct);

    public Task PauseWorkflowAsync(Guid id, PauseWorkflowCampaignRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/campaigns/workflows/{id}/pause", request, ct);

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

    public Task<IReadOnlyList<CampaignResponseDto>?> ListCampaignResponsesAsync(
        Guid tenantId, Guid businessUnitId, Guid campaignId, CancellationToken ct = default)
        => ListResponsesAsync(tenantId, businessUnitId, campaignId, ct);

    public Task<Guid> RecordResponseAsync(RecordCampaignResponseRequest request, CancellationToken ct = default) =>
        PostStructAsync<RecordCampaignResponseRequest, Guid>("/api/campaigns/responses", request, ct);

    public Task<Guid> RecordCampaignResponseAsync(RecordCampaignResponseRequest request, CancellationToken ct = default)
        => RecordResponseAsync(request, ct);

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

    // =========================================================================
    // User & Role Management
    // =========================================================================
    public async Task<Guid> CreateUserAsync(Guid tenantId, string email, string fullName, string password, Guid? roleId, Guid? buId)
    {
        return await PostStructAsync<CreateUserRequest, Guid>("/api/security/users",
            new CreateUserRequest(tenantId, email, fullName, password, roleId, buId));
    }

    public async Task<List<UserDto>?> ListUsersAsync(Guid tenantId, Guid? buId = null, string? search = null)
    {
        return await GetAsync<List<UserDto>>($"/api/security/users?tenantId={tenantId}&businessUnitId={buId}&search={search}");
    }

    public async Task AssignRoleToUserAsync(Guid userId, Guid roleId, Guid buId)
    {
        await PostAsync("/api/security/users/assign-role", new AssignRoleRequest(userId, roleId, buId));
    }

    public async Task<Guid> CreateUserAsync(CreateUserRequest request) =>
    await PostStructAsync<CreateUserRequest, Guid>("/api/security/users", request);

    public async Task AssignRoleToUserAsync(AssignRoleRequest request) =>
        await PostAsync("/api/security/users/assign-role", request);

    // =========================================================================
    // Security — missing methods referenced by screens
    // =========================================================================

    public Task<PagedResultDto<UserSummaryDto>?> ListUsersAsync(
        Guid tenantId, bool? isActiveFilter = null, string? searchTerm = null,
        int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()),
            ("isActiveFilter", isActiveFilter?.ToString()),
            ("search", searchTerm),
            ("page", page.ToString()),
            ("pageSize", pageSize.ToString()));
        return GetAsync<PagedResultDto<UserSummaryDto>>($"/api/security/users{qs}", ct);
    }

    public Task<UserDetailDto?> GetUserDetailAsync(Guid userId, Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<UserDetailDto>($"/api/security/users/{userId}{qs}", ct);
    }

    public Task UpdateUserFullNameAsync(Guid userId, Guid tenantId, string newFullName, CancellationToken ct = default) =>
        PutAsync($"/api/security/users/{userId}/full-name",
            new UpdateUserFullNameRequest(tenantId, newFullName), ct);

    public Task DeactivateUserAsync(Guid userId, Guid tenantId, CancellationToken ct = default) =>
        PostAsync($"/api/security/users/{userId}/deactivate",
            new DeactivateUserRequest(tenantId), ct);

    public Task ReactivateUserAsync(Guid userId, Guid tenantId, CancellationToken ct = default) =>
        PostAsync($"/api/security/users/{userId}/reactivate",
            new ReactivateUserRequest(tenantId), ct);

    public Task AssignRoleToUserAsync(Guid userId, Guid roleId, Guid assignmentBusinessUnitId, Guid tenantId, CancellationToken ct = default) =>
        PostAsync("/api/security/users/assign-role",
            new AssignRoleRequest(userId, roleId, assignmentBusinessUnitId), ct);

    public Task RevokeRoleFromUserAsync(Guid userId, Guid assignmentId, Guid tenantId, CancellationToken ct = default) =>
        PostAsync("/api/security/users/revoke-role",
            new RevokeRoleFromUserRequest(userId, assignmentId, tenantId), ct);

    public Task AssignDataAccessPolicyToUserAsync(Guid userId, Guid policyId, Guid tenantId, CancellationToken ct = default) =>
        PostAsync("/api/security/users/assign-policy",
            new AssignDataAccessPolicyToUserRequest(userId, policyId, tenantId), ct);

    public Task RevokeDataAccessPolicyFromUserAsync(Guid userId, Guid policyId, Guid tenantId, CancellationToken ct = default) =>
        PostAsync("/api/security/users/revoke-policy",
            new RevokeDataAccessPolicyFromUserRequest(userId, policyId, tenantId), ct);

    public Task ResetUserPasswordAsync(Guid userId, Guid tenantId, string newPassword, CancellationToken ct = default) =>
        PostAsync($"/api/security/users/{userId}/reset-password",
            new ResetUserPasswordRequest(tenantId, newPassword), ct);

    public Task<IReadOnlyList<ApplicationRoleDto>?> ListApplicationRolesAsync(Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<ApplicationRoleDto>>($"/api/security/roles{qs}", ct);
    }

    public Task<IReadOnlyList<DataAccessPolicyDto>?> ListDataAccessPoliciesAsync(Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<DataAccessPolicyDto>>($"/api/security/policies{qs}", ct);
    }

    public Task<Guid> CreateDataAccessPolicyAsync(CreateDataAccessPolicyRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateDataAccessPolicyRequest, Guid>("/api/security/policies", request, ct);

    public Task UpdateDataAccessPolicyAsync(UpdateDataAccessPolicyRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/security/policies/{request.PolicyId}", request, ct);

    public Task<IReadOnlyList<BuFlatDto>?> ListBusinessUnitsForTenantAsync(Guid tenantId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(("tenantId", tenantId.ToString()));
        return GetAsync<IReadOnlyList<BuFlatDto>>($"/api/enterprise/business-units{qs}", ct);
    }


}

// =============================================================================
// REQUEST / RESPONSE DTOs
// =============================================================================

// ── SECURITY MODULE REQUEST DTOs ──────────────────────────────────────
public sealed record CreateUserRequest(
    Guid TenantId,
    string Email,
    string FullName,
    string Password,
    Guid? RoleId = null,
    Guid? BusinessUnitId = null);

public sealed record AssignRoleRequest(
    Guid UserId,
    Guid RoleId,
    Guid BusinessUnitId);

public sealed record AssignPolicyRequest(
    Guid UserId,
    Guid PolicyId,
    Guid BusinessUnitId);
// ── SECURITY MODULE DTOs (for ApiClient) ─────────────────────────────────
public sealed record UserDto(
    Guid Id,
    string Email,
    string FullName,
    bool IsActive,
    DateTimeOffset CreatedAt,
    IReadOnlyList<RoleAssignmentDto> RoleAssignments,
    IReadOnlyList<Guid> PolicyIds);

public sealed record RoleAssignmentDto(
    Guid RoleId,
    string RoleName,
    Guid BusinessUnitId,
    DateTimeOffset AssignedAt);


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

// ── Enterprise Structure — Division ──────────────────────────────────────────
public sealed record DivisionDto(Guid Id, Guid EnterpriseId, Guid? ParentDivisionId, string Name, string? Description, string Status, int Depth, DateTimeOffset CreatedAt);
public sealed record CreateDivisionRequest(Guid TenantId, Guid EnterpriseId, string Name, string? Description = null, Guid? ParentDivisionId = null);
public sealed record ActivateDivisionRequest(Guid TenantId, Guid DivisionId);
public sealed record DeactivateDivisionRequest(Guid TenantId, Guid DivisionId);

// ── Enterprise Structure — Business Unit ─────────────────────────────────────
public sealed record CreateBusinessUnitRequest(Guid TenantId, Guid DivisionId, Guid LegalReportingUnitId, string Name, string? Description = null);
public sealed record DeactivateBusinessUnitRequest(Guid TenantId, Guid BusinessUnitId);
public sealed record BusinessUnitDto(Guid Id, Guid DivisionId, Guid LegalReportingUnitId, string Name, string? Description, bool IsActive, DateTimeOffset CreatedAt);

// ── Enterprise Structure — Department ────────────────────────────────────────
public sealed record CreateDepartmentRequest(Guid TenantId, Guid EnterpriseId, string Code, string Name, string ScopeType, string CostCenterCode);
public sealed record AssignDepartmentToBusinessUnitRequest(Guid TenantId, Guid DepartmentId, Guid BusinessUnitId);
public sealed record DepartmentDto(Guid Id, Guid EnterpriseId, string Code, string Name, string ScopeType, string CostCenterCode, bool IsActive, List<DepartmentAssignmentDto> Assignments);
public sealed record DepartmentAssignmentDto(Guid Id, Guid BusinessUnitId, bool IsActive, DateTimeOffset AssignedAt);

// ── Financial Ledger ──────────────────────────────────────────────────────────
public sealed record InitialiseLedgerRequest(Guid TenantId, Guid BusinessUnitId, Guid LegalEntityId, string BaseCurrency);
public sealed record AddAccountSegmentRequest(Guid TenantId, Guid BusinessUnitId, Guid ChartOfAccountsId, string Code, string Name, string AccountType);
public sealed record OpenLedgerRequest(Guid TenantId, Guid BusinessUnitId, Guid LedgerId, bool ConfirmIrreversible);
public sealed record LedgerOverviewDto(Guid Id, string Status, string BaseCurrency, DateTimeOffset? OpenedAt);
public sealed record AccountSegmentDto(Guid Id, string Code, string Name, string AccountType);

// ── CRM ───────────────────────────────────────────────────────────────────────
public sealed record AccountResponse(Guid AccountId, Guid BusinessUnitId, string Name,
    string AccountType, string Industry, string? Website, string? Email, string? Phone,
    string? BillingCity, string? BillingCountry, bool IsActive, DateTimeOffset CreatedAt);

public sealed record ContactResponse(Guid ContactId, Guid AccountId, string FullName,
    string FirstName, string LastName, string? JobTitle, string? Email, string? Phone,
    bool IsPrimary, bool IsActive, DateTimeOffset CreatedAt);

public sealed record CreateAccountApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string AccountType,
    string? Industry = null,
    string? Website = null,
    string? Email = null,
    string? Phone = null,
    string? BillingCity = null,
    string? BillingCountry = null);

public sealed record UpdateAccountApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string Name,
    string? Industry = null,
    string? Website = null,
    string? BillingCity = null,
    string? BillingCountry = null);

public sealed record DeactivateAccountApiRequest(
    Guid TenantId,
    Guid BusinessUnitId);

public sealed record CreateContactApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string FirstName,
    string LastName,
    string? JobTitle = null,
    string? Email = null,
    string? Phone = null,
    bool? IsPrimary = null);

public sealed record UpdateContactApiRequest(
    Guid TenantId,
    Guid BusinessUnitId,
    string FirstName,
    string LastName,
    string? JobTitle = null,
    string? Email = null,
    string? Phone = null);


public sealed record AccountSummaryDto(Guid Id, string Name, string AccountType, string? Industry, bool IsActive);
public sealed record AccountDetailDto(Guid Id, string Name, string AccountType, string? Industry, string? Email, string? Phone, bool IsActive);
public sealed record CreateAccountRequest(Guid TenantId, Guid BusinessUnitId, string Name, string AccountType, string? Industry);
public sealed record UpdateAccountRequest(Guid TenantId, Guid BusinessUnitId, string Name, string? Industry);
public sealed record DeactivateAccountRequest(Guid TenantId, Guid BusinessUnitId);
public sealed record ContactSummaryDto(Guid Id, string FirstName, string LastName, string? Email, bool IsActive);
public sealed record ContactDetailDto(Guid Id, string FirstName, string LastName, string? Email, string? Phone, Guid AccountId, bool IsActive);
public sealed record CreateContactRequest(Guid TenantId, Guid BusinessUnitId, Guid AccountId, string FirstName, string LastName, string? Email, string? Phone);
public sealed record UpdateContactRequest(Guid TenantId, Guid BusinessUnitId, string FirstName, string LastName, string? Email, string? Phone);
public sealed record LeadSummaryDto(Guid Id, string FirstName, string LastName, string? Company, string Status, string LeadSource);
public sealed record CreateLeadRequest(Guid TenantId, Guid BusinessUnitId, string FirstName, string LastName, string? Email, string? Company, string LeadSource);
public sealed record QualifyLeadRequest(Guid TenantId, Guid BusinessUnitId, Guid UserId, Guid? AccountId);
public sealed record DisqualifyLeadRequest(Guid TenantId, Guid BusinessUnitId, string Reason);
public sealed record ConvertLeadRequest(Guid TenantId, Guid BusinessUnitId, Guid AccountId, string OpportunityTitle, decimal? EstimatedValue, string? Currency);
public sealed record OpportunitySummaryDto(Guid Id, string Title, string Status, decimal? EstimatedValue, string? Currency, DateTimeOffset? ExpectedCloseDate);
public sealed record CreateOpportunityRequest(Guid TenantId, Guid BusinessUnitId, Guid AccountId, string Title, decimal? EstimatedValue, string? Currency);
public sealed record AdvanceStageRequest(Guid TenantId, Guid BusinessUnitId, string NewStage);
public sealed record MarkWonRequest(Guid TenantId, Guid BusinessUnitId, decimal? FinalValue, string? Currency);
public sealed record MarkLostRequest(Guid TenantId, Guid BusinessUnitId, string Reason);

// ── Sales ─────────────────────────────────────────────────────────────────────
public sealed record PipelineEntryDto(Guid Id, Guid OpportunityId, string Stage, decimal? EstimatedValue, decimal? WeightedValue, bool IsOpen, bool IsWon, bool IsLost);
public sealed record ForecastDto(string Stage, int OpportunityCount, decimal TotalWeightedValue);
public sealed record QuoteSummaryDto(Guid Id, string QuoteNumber, string Status, decimal TotalAmount, DateTimeOffset CreatedAt);
public sealed record CreateQuoteRequest(Guid TenantId, Guid BusinessUnitId, Guid OpportunityId, string QuoteNumber);
public sealed record AddQuoteLineRequest(Guid TenantId, Guid BusinessUnitId, string Description, int Quantity, decimal UnitPrice);
public sealed record IssueQuoteRequest(Guid TenantId, Guid BusinessUnitId);
public sealed record ApproveQuoteRequest(Guid TenantId, Guid BusinessUnitId);
public sealed record PriceListSummaryDto(Guid Id, string Name, bool IsActive, int ItemCount);
public sealed record CreatePriceListRequest(Guid TenantId, Guid BusinessUnitId, string Name, string Currency);
public sealed record SalesMethodDto(Guid Id, string Name, bool IsActive, int StageCount);
public sealed record CreateSalesMethodRequest(Guid TenantId, Guid BusinessUnitId, string Name);
public sealed record SalesTerritoryDto(Guid Id, string Name, string TerritoryType, bool IsActive, int RepCount);
public sealed record CreateTerritoryRequest(Guid TenantId, Guid BusinessUnitId, string Name, string TerritoryType);
public sealed record AssignRepresentativeRequest(Guid TenantId, Guid BusinessUnitId, Guid UserId, string FullName, string? Email);

// ── Campaign ──────────────────────────────────────────────────────────────────
public sealed record CampaignSegmentDto(Guid Id, string Name, string Description, string SourceType, string ExternalReferenceId, bool IsArchived, DateTimeOffset CreatedAt);
public sealed record CreateCampaignSegmentRequest(Guid TenantId, Guid BusinessUnitId, string Name, string Description, int SourceType, string ExternalReferenceId);
public sealed record ArchiveCampaignSegmentRequest(Guid TenantId, Guid BusinessUnitId);
public sealed record SingleSendCampaignDto(Guid Id, string Name, string Status, bool IsAbTest, Guid SegmentId, DateTimeOffset? ScheduledAt, string? WinningLabel, DateTimeOffset CreatedAt);
public sealed record CreateSingleSendCampaignRequest(Guid TenantId, Guid BusinessUnitId, string Name, Guid SegmentId, string VariantATemplateId, decimal VariantASplitRatio, string VariantALabel);
public sealed record CreateAbTestCampaignRequest(Guid TenantId, Guid BusinessUnitId, string Name, Guid SegmentId, string VariantATemplateId, decimal VariantASplitRatio, string VariantALabel, string VariantBTemplateId, decimal VariantBSplitRatio, string VariantBLabel);
public sealed record ScheduleCampaignRequest(Guid TenantId, Guid BusinessUnitId, DateTimeOffset ScheduledAt);
public sealed record SelectWinningVariantRequest(Guid TenantId, Guid BusinessUnitId, string WinningLabel);
public sealed record WorkflowCampaignDto(Guid Id, string Name, string Description, string Status, Guid SegmentId, int StepCount, DateTimeOffset CreatedAt);
public sealed record CreateWorkflowCampaignRequest(Guid TenantId, Guid BusinessUnitId, string Name, string Description, Guid SegmentId, decimal? BudgetAmount, string? BudgetCurrency);
public sealed record AddWorkflowStepRequest(Guid TenantId, Guid BusinessUnitId, string StepName, int ActionType, int StepOrder, string? ActionData);
public sealed record AddWorkflowTransitionRequest(Guid TenantId, Guid BusinessUnitId, Guid FromStepId, Guid ToStepId, int ConditionType);
public sealed record ActivateWorkflowCampaignRequest(Guid TenantId, Guid BusinessUnitId);
public sealed record PauseWorkflowCampaignRequest(Guid TenantId, Guid BusinessUnitId);
public sealed record EnrollmentDto(Guid Id, Guid ContactId, string Status, Guid? CurrentStepId, DateTimeOffset EnrolledAt, DateTimeOffset? CompletedAt);
public sealed record EnrollContactRequest(Guid TenantId, Guid BusinessUnitId, Guid WorkflowCampaignId, Guid ContactId);
public sealed record ExitEnrollmentRequest(Guid TenantId, Guid BusinessUnitId, Guid CampaignEnrollmentId, string Reason);
public sealed record CampaignResponseDto(Guid Id, Guid ContactId, Guid CampaignId, string ResponseType, string? Notes, DateTimeOffset RecordedAt);
public sealed record RecordCampaignResponseRequest(Guid TenantId, Guid BusinessUnitId, Guid CampaignId, Guid ContactId, int ResponseType, string? Notes);

// ── Security — full DTO set for screens ──────────────────────────────────────

public sealed record PagedResultDto<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize)
{
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasNextPage => Page < TotalPages;
    public bool HasPreviousPage => Page > 1;
}

public sealed record UserSummaryDto(
    Guid UserId,
    string Email,
    string FullName,
    bool IsActive,
    DateTimeOffset CreatedAt,
    int RoleCount);

public sealed record UserDetailDto(
    Guid UserId,
    Guid TenantId,
    string Email,
    string FullName,
    bool IsActive,
    DateTimeOffset CreatedAt,
    IReadOnlyList<UserRoleAssignmentDto> RoleAssignments,
    IReadOnlyList<UserDataAccessPolicyDto> DataAccessPolicies);

public sealed record UserRoleAssignmentDto(
    Guid AssignmentId,
    Guid RoleId,
    string RoleName,
    string ContextName,
    Guid BusinessUnitId,
    DateTimeOffset AssignedAt);

public sealed record UserDataAccessPolicyDto(
    Guid PolicyId,
    string PolicyName,
    DateTimeOffset AssignedAt);

public sealed record ApplicationRoleDto(
    Guid RoleId,
    string Name,
    string Description,
    string ContextName,
    bool IsSystemRole,
    IReadOnlyList<string> Permissions);

public sealed record DataAccessPolicyDto(
    Guid PolicyId,
    string Name,
    IReadOnlyList<Guid> AllowedBusinessUnitIds,
    IReadOnlyList<Guid> AllowedLegalEntityIds);

public sealed record BuFlatDto(Guid Id, Guid DivisionId, string Name, bool IsActive);

// ── Security — request records ────────────────────────────────────────────────
public sealed record UpdateUserFullNameRequest(Guid TenantId, string NewFullName);
public sealed record DeactivateUserRequest(Guid TenantId);
public sealed record ReactivateUserRequest(Guid TenantId);
public sealed record RevokeRoleFromUserRequest(Guid UserId, Guid AssignmentId, Guid TenantId);
public sealed record AssignDataAccessPolicyToUserRequest(Guid UserId, Guid PolicyId, Guid TenantId);
public sealed record RevokeDataAccessPolicyFromUserRequest(Guid UserId, Guid PolicyId, Guid TenantId);
public sealed record ResetUserPasswordRequest(Guid TenantId, string NewPassword);
public sealed record CreateDataAccessPolicyRequest(
    Guid TenantId, string Name,
    List<Guid>? AllowedBusinessUnitIds = null,
    List<Guid>? AllowedLegalEntityIds = null);
public sealed record UpdateDataAccessPolicyRequest(
    Guid TenantId, Guid PolicyId, string Name,
    List<Guid>? AllowedBusinessUnitIds = null,
    List<Guid>? AllowedLegalEntityIds = null);
public sealed record AssignRoleToUserRequest(Guid UserId, Guid RoleId, Guid BusinessUnitId, Guid TenantId);
public sealed record CreateApplicationRoleRequest(
    Guid TenantId, string Name, string ContextName,
    string? Description = null, bool IsSystemRole = false,
    List<string>? Permissions = null);