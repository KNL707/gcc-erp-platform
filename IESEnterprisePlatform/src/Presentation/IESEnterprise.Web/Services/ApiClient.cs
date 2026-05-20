using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IESEnterprise.Web.Services;

/// <summary>
/// HTTP client wrapper for all API calls from the Web Blazor app.
/// Blazor screens inject ApiClient — never IMediator directly.
/// All bounded context commands/queries are forwarded to the API via HTTP.
/// The API hosts MediatR and all bounded context handlers.
/// </summary>
public sealed class ApiClient
{
    private readonly HttpClient _http;

    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public ApiClient(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("api");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    // Reference-type results (lists, DTOs) — nullable return is intentional
    private async Task<T?> GetAsync<T>(string url, CancellationToken ct = default)
        where T : class
    {
        var response = await _http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(_json, ct);
    }

    // Value-type results (Guid from create commands) — non-nullable, throws on failure
    private async Task<TResult> PostStructAsync<TCommand, TResult>(
        string url, TCommand command, CancellationToken ct = default)
        where TResult : struct
    {
        var response = await _http.PostAsJsonAsync(url, command, _json, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<TResult>(_json, ct);
    }

    private async Task PostAsync<TCommand>(
        string url, TCommand command, CancellationToken ct = default)
    {
        var response = await _http.PostAsJsonAsync(url, command, _json, ct);
        response.EnsureSuccessStatusCode();
    }

    private async Task PutAsync<TCommand>(
        string url, TCommand command, CancellationToken ct = default)
    {
        var response = await _http.PutAsJsonAsync(url, command, _json, ct);
        response.EnsureSuccessStatusCode();
    }

    private async Task DeleteAsync(string url, CancellationToken ct = default)
    {
        var response = await _http.DeleteAsync(url, ct);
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

    public Task<Guid> CreateLegalEntityAsync(CreateLegalEntityRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateLegalEntityRequest, Guid>("/api/enterprise/legal-entities", request, ct);

    public Task<Guid> CreateLegalReportingUnitAsync(CreateLegalReportingUnitRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateLegalReportingUnitRequest, Guid>("/api/enterprise/legal-reporting-units", request, ct);

    public Task<Guid> CreateBusinessUnitAsync(CreateBusinessUnitRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateBusinessUnitRequest, Guid>("/api/enterprise/business-units", request, ct);

    public Task<IReadOnlyList<BusinessUnitDto>?> GetUserBusinessUnitsAsync(
        Guid userId, Guid tenantId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<BusinessUnitDto>>($"/api/enterprise/business-units?userId={userId}&tenantId={tenantId}", ct);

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

    public Task<IReadOnlyList<AccountSummaryDto>?> ListAccountsAsync(
        Guid tenantId, Guid businessUnitId,
        string? type = null, string? industry = null, string? status = null,
        CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()),
            ("type", type), ("industry", industry), ("status", status));
        return GetAsync<IReadOnlyList<AccountSummaryDto>>($"/api/crm/accounts{qs}", ct);
    }

    public Task<AccountDetailDto?> GetAccountAsync(Guid id, CancellationToken ct = default) =>
        GetAsync<AccountDetailDto>($"/api/crm/accounts/{id}", ct);

    public Task<Guid> CreateAccountAsync(CreateAccountRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateAccountRequest, Guid>("/api/crm/accounts", request, ct);

    public Task UpdateAccountAsync(Guid id, UpdateAccountRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/accounts/{id}", request, ct);

    public Task DeactivateAccountAsync(Guid id, DeactivateAccountRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/accounts/{id}/deactivate", request, ct);

    // =========================================================================
    // CRM — Contacts
    // =========================================================================

    public Task<IReadOnlyList<ContactSummaryDto>?> ListContactsAsync(
        Guid tenantId, Guid businessUnitId, Guid? accountId = null, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()),
            ("accountId", accountId?.ToString()));
        return GetAsync<IReadOnlyList<ContactSummaryDto>>($"/api/crm/contacts{qs}", ct);
    }

    public Task<ContactDetailDto?> GetContactAsync(Guid id, CancellationToken ct = default) =>
        GetAsync<ContactDetailDto>($"/api/crm/contacts/{id}", ct);

    public Task<Guid> CreateContactAsync(CreateContactRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateContactRequest, Guid>("/api/crm/contacts", request, ct);

    public Task UpdateContactAsync(Guid id, UpdateContactRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/contacts/{id}", request, ct);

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

    public Task AdvanceOpportunityStageAsync(Guid id, AdvanceStageRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/opportunities/{id}/advance-stage", request, ct);

    public Task MarkOpportunityWonAsync(Guid id, MarkWonRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/opportunities/{id}/won", request, ct);

    public Task MarkOpportunityLostAsync(Guid id, MarkLostRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/crm/opportunities/{id}/lost", request, ct);

    // =========================================================================
    // SALES — Pipeline + Forecast
    // =========================================================================

    public Task<IReadOnlyList<PipelineEntryDto>?> GetPipelineAsync(
        Guid tenantId, Guid businessUnitId,
        string? stage = null, Guid? territoryId = null, Guid? repId = null,
        CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()),
            ("stage", stage), ("territoryId", territoryId?.ToString()), ("repId", repId?.ToString()));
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

    public Task<IReadOnlyList<QuoteSummaryDto>?> ListQuotesByOpportunityAsync(
        Guid tenantId, Guid businessUnitId, Guid opportunityId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()),
            ("opportunityId", opportunityId.ToString()));
        return GetAsync<IReadOnlyList<QuoteSummaryDto>>($"/api/sales/quotes{qs}", ct);
    }

    public Task<Guid> CreateQuoteAsync(CreateQuoteRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateQuoteRequest, Guid>("/api/sales/quotes", request, ct);

    public Task AddQuoteLineAsync(Guid quoteId, AddQuoteLineRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/sales/quotes/{quoteId}/lines", request, ct);

    public Task IssueQuoteAsync(Guid quoteId, IssueQuoteRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/quotes/{quoteId}/issue", request, ct);

    public Task ApproveQuoteAsync(Guid quoteId, ApproveQuoteRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/sales/quotes/{quoteId}/approve", request, ct);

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
    // SALES — Methods + Territories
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

    public Task AssignRepresentativeAsync(Guid territoryId, AssignRepresentativeRequest request, CancellationToken ct = default) =>
        PostAsync($"/api/sales/territories/{territoryId}/representatives", request, ct);

    // =========================================================================
    // CAMPAIGN — Segments
    // =========================================================================

    public Task<IReadOnlyList<CampaignSegmentDto>?> ListCampaignSegmentsAsync(
        Guid tenantId, Guid businessUnitId, bool includeArchived = false, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()),
            ("includeArchived", includeArchived.ToString().ToLower()));
        return GetAsync<IReadOnlyList<CampaignSegmentDto>>($"/api/campaigns/segments{qs}", ct);
    }

    public Task<Guid> CreateCampaignSegmentAsync(CreateCampaignSegmentRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateCampaignSegmentRequest, Guid>("/api/campaigns/segments", request, ct);

    public Task ArchiveCampaignSegmentAsync(Guid id, ArchiveCampaignSegmentRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/campaigns/segments/{id}/archive", request, ct);

    // =========================================================================
    // CAMPAIGN — SingleSend Campaigns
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
        PutAsync($"/api/campaigns/single-send/{id}/winning-variant", request, ct);

    // =========================================================================
    // CAMPAIGN — Workflow Campaigns
    // =========================================================================

    public Task<IReadOnlyList<WorkflowCampaignDto>?> ListWorkflowCampaignsAsync(
        Guid tenantId, Guid businessUnitId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()));
        return GetAsync<IReadOnlyList<WorkflowCampaignDto>>($"/api/campaigns/workflow{qs}", ct);
    }

    public Task<Guid> CreateWorkflowCampaignAsync(CreateWorkflowCampaignRequest request, CancellationToken ct = default) =>
        PostStructAsync<CreateWorkflowCampaignRequest, Guid>("/api/campaigns/workflow", request, ct);

    public Task<Guid> AddWorkflowStepAsync(Guid campaignId, AddWorkflowStepRequest request, CancellationToken ct = default) =>
        PostStructAsync<AddWorkflowStepRequest, Guid>($"/api/campaigns/workflow/{campaignId}/steps", request, ct);

    public Task<Guid> AddWorkflowTransitionAsync(Guid campaignId, AddWorkflowTransitionRequest request, CancellationToken ct = default) =>
        PostStructAsync<AddWorkflowTransitionRequest, Guid>($"/api/campaigns/workflow/{campaignId}/transitions", request, ct);

    public Task ActivateWorkflowCampaignAsync(Guid id, ActivateWorkflowCampaignRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/campaigns/workflow/{id}/activate", request, ct);

    public Task PauseWorkflowCampaignAsync(Guid id, PauseWorkflowCampaignRequest request, CancellationToken ct = default) =>
        PutAsync($"/api/campaigns/workflow/{id}/pause", request, ct);

    // =========================================================================
    // CAMPAIGN — Enrollments + Responses
    // =========================================================================

    public Task<IReadOnlyList<EnrollmentDto>?> ListEnrollmentsAsync(
        Guid tenantId, Guid businessUnitId, Guid workflowCampaignId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()),
            ("workflowCampaignId", workflowCampaignId.ToString()));
        return GetAsync<IReadOnlyList<EnrollmentDto>>($"/api/campaigns/enrollments{qs}", ct);
    }

    public Task<Guid> EnrollContactAsync(EnrollContactRequest request, CancellationToken ct = default) =>
        PostStructAsync<EnrollContactRequest, Guid>("/api/campaigns/enrollments", request, ct);

    public Task<Guid> RecordCampaignResponseAsync(RecordCampaignResponseRequest request, CancellationToken ct = default) =>
        PostStructAsync<RecordCampaignResponseRequest, Guid>("/api/campaigns/responses", request, ct);

    public Task<IReadOnlyList<CampaignResponseDto>?> ListCampaignResponsesAsync(
        Guid tenantId, Guid businessUnitId, Guid campaignId, CancellationToken ct = default)
    {
        var qs = BuildQueryString(
            ("tenantId", tenantId.ToString()), ("businessUnitId", businessUnitId.ToString()),
            ("campaignId", campaignId.ToString()));
        return GetAsync<IReadOnlyList<CampaignResponseDto>>($"/api/campaigns/responses{qs}", ct);
    }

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
}

// =============================================================================
// REQUEST / RESPONSE DTOs
// Mirrors the command and query DTOs from each bounded context.
// These are HTTP-layer contracts — not the domain command records themselves.
// =============================================================================

// ── Platform ──────────────────────────────────────────────────────────────────
public sealed record TenantSummaryDto(Guid Id, string Slug, string CompanyName, string Status, DateTimeOffset CreatedAt);
public sealed record TenantDetailDto(Guid Id, string Slug, string CompanyName, string Status, string OwnerEmail, string Template, DateTimeOffset CreatedAt);
public sealed record CreateTenantRequest(string TenantSlug, string CompanyName, string OwnerEmail, string TemplateCode, List<string> EnabledModules);

// ── Enterprise Structure ──────────────────────────────────────────────────────
public sealed record CreateEnterpriseRequest(Guid TenantId, string Name, string? Description);
public sealed record CreateLegalEntityRequest(Guid TenantId, Guid EnterpriseId, string Name, string JurisdictionCode, string TaxRegistrationNumber, string CommercialLicenseNumber);
public sealed record CreateLegalReportingUnitRequest(Guid TenantId, Guid LegalEntityId, string Name, string Code);
public sealed record CreateBusinessUnitRequest(Guid TenantId, Guid LegalReportingUnitId, string Name, string Code);
public sealed record BusinessUnitDto(Guid Id, string Name, string Code);

// ── Financial Ledger ──────────────────────────────────────────────────────────
public sealed record InitialiseLedgerRequest(Guid TenantId, Guid BusinessUnitId, Guid LegalEntityId, string BaseCurrency);
public sealed record AddAccountSegmentRequest(Guid TenantId, Guid BusinessUnitId, Guid ChartOfAccountsId, string Code, string Name, string AccountType);
public sealed record OpenLedgerRequest(Guid TenantId, Guid BusinessUnitId, Guid LedgerId, bool ConfirmIrreversible);
public sealed record LedgerOverviewDto(Guid Id, string Status, string BaseCurrency, DateTimeOffset? OpenedAt);
public sealed record AccountSegmentDto(Guid Id, string Code, string Name, string AccountType);

// ── CRM ───────────────────────────────────────────────────────────────────────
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
public sealed record CampaignResponseDto(Guid Id, Guid ContactId, Guid CampaignId, string ResponseType, string? Notes, DateTimeOffset RecordedAt);
public sealed record RecordCampaignResponseRequest(Guid TenantId, Guid BusinessUnitId, Guid CampaignId, Guid ContactId, int ResponseType, string? Notes);