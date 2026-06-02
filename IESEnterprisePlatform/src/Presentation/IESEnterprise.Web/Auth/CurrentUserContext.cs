using System.Security.Claims;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.AspNetCore.Components.Authorization;

namespace IESEnterprise.Web.Auth;

/// <summary>
/// Provides the identity and authorisation context of the authenticated tenant user.
/// Identical contract to OpsPortal — both apps share the same claim names
/// issued by the OpenIddict server.
/// </summary>
public interface ICurrentUserContext
{
    Guid UserId { get; }
    TenantId TenantId { get; }
    string TenantSlug { get; }
    Guid BusinessUnitId { get; }
    string DisplayName { get; }
    string Email { get; }
    IReadOnlyList<string> Roles { get; }
    bool IsInRole(string role);
    bool IsResolved { get; }
}

/// <summary>
/// Implements ICurrentUserContext by reading the authenticated user's claims.
/// Claims are populated by OpenIddict after the OIDC authorization code flow completes.
///
/// Expected claims on the cookie principal (set during /signin-oidc callback):
///   sub           → UserId (Guid)
///   tenant_id     → TenantId (Guid)
///   tenant_slug   → TenantSlug (string)
///   bu_id         → Active BusinessUnitId (Guid)
///   name          → DisplayName
///   email         → Email
///   role          → one or more role names
///   access_token  → Raw JWT — explicitly copied in /signin-oidc callback
///
/// InitialiseAsync() MUST be called once from TenantAwareComponentBase before
/// any property getter or ApiClient call is made. It populates _principal and
/// writes the bearer token + slug into their respective accessors.
/// </summary>
public sealed class BlazorCurrentUserContext : ICurrentUserContext
{
    private readonly AuthenticationStateProvider _authStateProvider;
    private readonly TenantSlugAccessor _slugAccessor;
    private readonly BearerTokenAccessor _tokenAccessor;

    private ClaimsPrincipal? _principal;

    public BlazorCurrentUserContext(
        AuthenticationStateProvider authStateProvider,
        TenantSlugAccessor slugAccessor,
        BearerTokenAccessor tokenAccessor)
    {
        _authStateProvider = authStateProvider;
        _slugAccessor = slugAccessor;
        _tokenAccessor = tokenAccessor;
    }

    // ── Principal access ────────────────────────────────────────────────────────

    /// <summary>
    /// Safe synchronous accessor — returns the cached principal after
    /// InitialiseAsync() has run. Falls back to an empty principal (no claims)
    /// rather than throwing, so property getters return safe defaults.
    /// </summary>
    private ClaimsPrincipal Principal =>
        _principal ?? new ClaimsPrincipal(new ClaimsIdentity());

    // ── ICurrentUserContext properties ──────────────────────────────────────────

    public Guid UserId
    {
        get
        {
            var raw = Principal.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? Principal.FindFirstValue("sub");
            return Guid.TryParse(raw, out var id) ? id : Guid.Empty;
        }
    }

    public TenantId TenantId
    {
        get
        {
            var raw = Principal.FindFirstValue("tenant_id");
            return Guid.TryParse(raw, out var id) ? new TenantId(id) : new TenantId(Guid.Empty);
        }
    }

    public string TenantSlug =>
        Principal.FindFirstValue("tenant_slug") ?? string.Empty;

    public Guid BusinessUnitId
    {
        get
        {
            var raw = Principal.FindFirstValue("bu_id");
            return Guid.TryParse(raw, out var id) ? id : Guid.Empty;
        }
    }

    public string DisplayName =>
        Principal.FindFirstValue(ClaimTypes.Name)
     ?? Principal.FindFirstValue("name")
     ?? "Unknown";

    public string Email =>
        Principal.FindFirstValue(ClaimTypes.Email)
     ?? Principal.FindFirstValue("email")
     ?? string.Empty;

    public IReadOnlyList<string> Roles =>
        Principal.FindAll(ClaimTypes.Role)
                 .Select(c => c.Value)
                 .ToList()
                 .AsReadOnly();

    public bool IsInRole(string role) => Principal.IsInRole(role);

    public bool IsResolved =>
        Principal.Identity?.IsAuthenticated == true
        && UserId != Guid.Empty
        && TenantId.Value != Guid.Empty;

    // ── Initialisation ──────────────────────────────────────────────────────────

    /// <summary>
    /// Resolves and caches the ClaimsPrincipal from AuthenticationStateProvider.
    /// Also populates TenantSlugAccessor and BearerTokenAccessor so that
    /// ApiClient can attach the correct X-Tenant-Slug and Authorization headers
    /// on every outbound request within this Blazor circuit.
    ///
    /// Called once from TenantAwareComponentBase.OnInitializedAsync().
    /// Safe to call multiple times — subsequent calls are no-ops if already resolved.
    /// </summary>
    public async Task InitialiseAsync()
    {
        if (_principal is not null) return;   // already resolved — no-op

        var state = await _authStateProvider.GetAuthenticationStateAsync();
        _principal = state.User;

        // ── Populate slug accessor (used by TenantHeaderHandler + ApiClient) ──
        _slugAccessor.Slug = _principal.FindFirstValue("tenant_slug") ?? string.Empty;

        // ── Populate bearer token accessor (used by ApiClient) ───────────────
        // The access_token claim is explicitly copied into the cookie principal
        // during the /signin-oidc callback in Program.cs. It is NOT present on
        // the OpenIddict OIDC principal by default — it must be added explicitly.
        _tokenAccessor.Token =
            _principal.FindFirstValue("urn:oidc:access_token") 
            ?? _principal.FindFirstValue("access_token");  // fallback for compatibility
    }
}
