using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IESEnterprise.OpsPortal.Services;

/// <summary>
/// HTTP client wrapper for all API calls from the OpsPortal Blazor app.
/// OpsPortal screens inject OpsApiClient — never IMediator directly (rule 5.18).
/// </summary>
public sealed class OpsApiClient
{
    private readonly HttpClient _http;

    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public OpsApiClient(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("api");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private async Task<T?> GetAsync<T>(string url, CancellationToken ct = default)
        where T : class
    {
        var response = await _http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(_json, ct);
    }

    private async Task<TResult> PostStructAsync<TCommand, TResult>(
        string url, TCommand command, CancellationToken ct = default)
        where TResult : struct
    {
        var response = await _http.PostAsJsonAsync(url, command, _json, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<TResult>(_json, ct);
    }

    private async Task<TResult?> PostAsync<TCommand, TResult>(
        string url, TCommand command, CancellationToken ct = default)
        where TResult : class
    {
        var response = await _http.PostAsJsonAsync(url, command, _json, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<TResult>(_json, ct);
    }

    private async Task PutAsync<TCommand>(
        string url, TCommand command, CancellationToken ct = default)
    {
        var response = await _http.PutAsJsonAsync(url, command, _json, ct);
        response.EnsureSuccessStatusCode();
    }

    // =========================================================================
    // TENANT MANAGEMENT
    // =========================================================================

    /// <summary>Lists all tenants. search matches slug or company name. status = All|Provisioning|Active|Suspended.</summary>
    public Task<IReadOnlyList<TenantSummaryResponse>?> ListTenantsAsync(
        string? search = null,
        string? status = null,
        CancellationToken ct = default)
    {        
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
            parts.Add($"search={Uri.EscapeDataString(search)}");
        if (!string.IsNullOrWhiteSpace(status) && status != "All")
            parts.Add($"status={Uri.EscapeDataString(status)}");

        var qs = parts.Count > 0 ? "?" + string.Join("&", parts) : string.Empty;
        return GetAsync<IReadOnlyList<TenantSummaryResponse>>($"/api/tenants{qs}", ct);
    }

    /// <summary>Returns full detail for a single tenant.</summary>
    public Task<TenantDetailResponse?> GetTenantAsync(Guid id, CancellationToken ct = default) =>
        GetAsync<TenantDetailResponse>($"/api/tenants/{id}", ct);

    /// <summary>
    /// Creates a new tenant.
    /// TierCode: "Isolated" or "Standard" (NOT "Silo").
    /// TemplateCode: "UAE-Single" | "UAE-Multi" | "KSA-Single" | "KSA-Multi" | "GCC-Multi".
    /// Returns CreateTenantResult with TenantId, Slug, Status.
    /// </summary>
    public Task<CreateTenantResult?> CreateTenantAsync(
        CreateTenantRequest request, CancellationToken ct = default) =>
        PostAsync<CreateTenantRequest, CreateTenantResult>("/api/tenants", request, ct);

    /// <summary>Suspends an active tenant. Reason is required.</summary>
    public Task SuspendTenantAsync(Guid id, string reason, CancellationToken ct = default) =>
        PutAsync($"/api/tenants/{id}/suspend", new { Reason = reason }, ct);

    /// <summary>Reactivates a suspended tenant.</summary>
    public Task ReactivateTenantAsync(Guid id, CancellationToken ct = default) =>
        PutAsync($"/api/tenants/{id}/reactivate", new { }, ct);
}

// ── DTOs — OpsPortal namespace, parallel to API contracts, never shared ───────

/// <summary>Matches ListTenantsQuery → TenantSummaryResponse from Provisioning.</summary>
public sealed record TenantSummaryResponse(
    Guid Id,
    string CompanyName,
    string Slug,
    string Status,
    DateTimeOffset ProvisionedAt);

/// <summary>Matches GetTenantQuery → TenantResponse from Provisioning.</summary>
public sealed record TenantDetailResponse(
    Guid TenantId,
    string Slug,
    string CompanyName,
    string OwnerEmail,
    string Tier,
    string Template,
    string Status,
    IReadOnlyList<string> EnabledModules,
    DateTimeOffset ProvisionedAt);

/// <summary>
/// Matches CreateTenantCommand signature exactly:
/// Slug, CompanyName, OwnerEmail, TierCode, TemplateCode, EnabledModules.
/// TierCode: "Isolated" | "Standard"
/// TemplateCode: "UAE-Single" | "UAE-Multi" | "KSA-Single" | "KSA-Multi" | "GCC-Multi"
/// </summary>
public sealed record CreateTenantRequest(
    string Slug,
    string CompanyName,
    string OwnerEmail,
    string TierCode,
    string TemplateCode,
    List<string> EnabledModules);

/// <summary>Matches CreateTenantResult returned by the API.</summary>
public sealed record CreateTenantResult(
    Guid TenantId,
    string Slug,
    string Status);