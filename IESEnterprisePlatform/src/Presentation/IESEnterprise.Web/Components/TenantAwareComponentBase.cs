using IESEnterprise.Web.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace IESEnterprise.Web.Components;

/// <summary>
/// Base class for all Blazor pages that need TenantId and BusinessUnitId
/// from the authenticated user's JWT claims.
///
/// Inherit from this instead of ComponentBase on any page that calls ApiClient
/// with tenantId / businessUnitId parameters.
///
/// Usage:
///   @inherits TenantAwareComponentBase
///
/// Override OnTenantLoadAsync() instead of OnInitializedAsync().
/// TenantId and BusinessUnitId are guaranteed non-empty before OnTenantLoadAsync fires.
/// TenantSlugAccessor is also populated here so TenantHeaderHandler can attach
/// X-Tenant-Slug to every outbound API request without touching AuthStateProvider
/// outside the component scope.
/// </summary>
public abstract class TenantAwareComponentBase : ComponentBase
{
    [CascadingParameter]
    private Task<AuthenticationState>? AuthState { get; set; }

    [Inject]
    private TenantSlugAccessor SlugAccessor { get; set; } = null!;

    [Inject]
    private BearerTokenAccessor TokenAccessor { get; set; } = null!;

    /// <summary>The current tenant's ID, read from the "tenant_id" JWT claim.</summary>
    protected Guid TenantId { get; private set; } = Guid.Empty;

    /// <summary>
    /// The current user's default business unit ID, read from the "bu_id" JWT claim.
    /// Guid.Empty in Phase 1 — real value from Sprint 11 onward.
    /// </summary>
    protected Guid BusinessUnitId { get; private set; } = Guid.Empty;

    /// <summary>True once claims have been resolved from AuthState.</summary>
    protected bool ClaimsResolved { get; private set; }

    /// <summary>Non-null when claim resolution fails. Render a banner when set.</summary>
    protected string? ClaimError { get; private set; }

    /// <summary>
    /// Override this instead of OnInitializedAsync.
    /// Only called when TenantId is successfully resolved (non-empty).
    /// </summary>
    protected virtual Task OnTenantLoadAsync() => Task.CompletedTask;

    protected override async Task OnInitializedAsync()
    {
        // Skip during SSR pre-render — no SignalR circuit exists yet so
        // BearerTokenAccessor.Token is null and all API calls return 401.
        // Blazor Server calls OnInitializedAsync twice:
        //   Pass 1: server-side pre-render (EndpointHtmlRenderer) — skip here
        //   Pass 2: interactive circuit after client connects — run normally
        if (!RendererInfo.IsInteractive) return;

        await ResolveClaims();

        if (TenantId != Guid.Empty)
            await OnTenantLoadAsync();
    }

    private async Task ResolveClaims()
    {
        if (AuthState is null)
        {
            ClaimError = "Authentication state is unavailable.";
            return;
        }

        var state = await AuthState;
        var user = state.User;

        if (user.Identity?.IsAuthenticated != true)
        {
            ClaimError = "User is not authenticated.";
            return;
        }

        var tenantIdClaim = user.FindFirst("tenant_id")?.Value;
        var tenantSlugClaim = user.FindFirst("tenant_slug")?.Value;

        if (!Guid.TryParse(tenantIdClaim, out var tenantId) || tenantId == Guid.Empty)
        {
            ClaimError =
                $"The 'tenant_id' claim is missing or empty (value: '{tenantIdClaim ?? "null"}')." +
                " Ensure DevTenantSeeder has run and the login flow passes a valid tenant GUID.";
            return;
        }

        Guid.TryParse(user.FindFirst("bu_id")?.Value, out var buId);

        TenantId = tenantId;
        BusinessUnitId = buId;
        ClaimsResolved = true;

        // Populate the scoped accessor so TenantHeaderHandler can attach
        // X-Tenant-Slug without calling AuthenticationStateProvider from
        // outside the Blazor component scope.
        SlugAccessor.Slug = tenantSlugClaim ?? string.Empty;

        // Populate BearerTokenAccessor from the cookie principal claim.
        // The access_token is stored as "urn:oidc:access_token" during /signin-oidc.
        // This claim name avoids collision with any standard OIDC claim names.
        TokenAccessor.Token =
            user.FindFirst("urn:oidc:access_token")?.Value
            // fallback for older sessions that used the plain name
            ?? user.FindFirst("access_token")?.Value;
    }
}