// Location: src/Presentation/IESEnterprise.Web/Auth/CurrentUserContext.cs
//
// ACTION REQUIRED: DELETE BlazorCurrentUserContext.cs from the same folder.
// That file is the old version — it defines a second BlazorCurrentUserContext
// class in the same namespace, causing CS0101 (duplicate type definition) and
// importing IESEnterprise.OpsPortal.Auth which doesn't exist in this project.
// This file is the single authoritative definition of both the interface and
// the implementation.

using System.Security.Claims;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.AspNetCore.Components.Authorization;

namespace IESEnterprise.Web.Auth;

/// <summary>
/// Provides the identity and authorisation context of the authenticated tenant user.
/// </summary>
public interface ICurrentUserContext
{
    Guid UserId { get; }
    TenantId TenantId { get; }
    string TenantSlug { get; }
    Guid BusinessUnitId { get; }
    IReadOnlyList<Guid> AllowedBusinessUnitIds { get; }
    string DisplayName { get; }
    string Email { get; }
    IReadOnlyList<string> Roles { get; }
    bool IsInRole(string role);
    bool IsResolved { get; }
}

/// <summary>
/// Implements ICurrentUserContext by reading the authenticated user's claims.
///
/// Expected claims (set during /signin-oidc callback):
///   sub           → UserId (Guid)
///   tenant_id     → TenantId (Guid)
///   tenant_slug   → TenantSlug (string)
///   bu_id         → Primary BusinessUnitId (Guid)
///   allowed_bus   → Comma-separated list of allowed BU Guids (Phase 2; optional)
///   name          → DisplayName
///   email         → Email
///   role          → one or more role names
///   urn:oidc:access_token or access_token → Raw JWT
///
/// InitialiseAsync() MUST be called once before any property getter or
/// ApiClient call. Call it from MainLayout.OnInitializedAsync() guarded
/// behind RendererInfo.IsInteractive to avoid caching an unauthenticated
/// principal during SSR prerender.
///
/// Safe to call multiple times — subsequent calls are no-ops.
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

    /// <summary>
    /// Returns the tenant's strongly-typed TenantId.
    /// Only call this when IsResolved is true. The TenantId VO constructor
    /// throws on Guid.Empty by design — calling this before InitialiseAsync
    /// completes will throw InvalidOperationException rather than silently
    /// returning a zero GUID.
    /// </summary>
    public TenantId TenantId
    {
        get
        {
            var raw = Principal.FindFirstValue("tenant_id");
            if (Guid.TryParse(raw, out var id) && id != Guid.Empty)
                return new TenantId(id);

            throw new InvalidOperationException(
                "TenantId is not available. Ensure InitialiseAsync() has completed " +
                "and IsResolved is true before accessing TenantId.");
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

    /// <summary>
    /// Populated by InitialiseAsync() from the "allowed_bus" claim (comma-separated
    /// Guid list). Falls back to a single-item list containing BusinessUnitId until
    /// issue #44 (JWT bu_id using wrong source) is resolved and "allowed_bus" is
    /// emitted by the token endpoint.
    /// </summary>
    public IReadOnlyList<Guid> AllowedBusinessUnitIds { get; private set; } =
        Array.Empty<Guid>();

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

    //public bool IsInRole(string role) => Principal.IsInRole(role);
    public bool IsInRole(string role)
    {
        if (Principal is null) return false;

        // OpenIddict issues "role", but OIDC/Cookie middleware might reconstruct using the long WS-Fed URI
        var knownRoleClaimTypes = new[]
        {
        System.Security.Claims.ClaimTypes.Role, // "http://schemas.microsoft.com/ws/2008/06/identity/claims/role"
        "role"                                   // OpenIddict short name
    };

        return Principal.Claims.Any(c =>
            knownRoleClaimTypes.Contains(c.Type) &&
            string.Equals(c.Value, role, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Returns true when the principal is authenticated, has a non-empty UserId,
    /// and has a non-empty tenant_id claim.
    ///
    /// Reads the raw claim — does NOT access the TenantId property getter because
    /// that throws on Guid.Empty by design, which would cause IsResolved itself
    /// to throw rather than return false.
    /// </summary>
    public bool IsResolved
    {
        get
        {
            if (Principal.Identity?.IsAuthenticated != true) return false;
            if (UserId == Guid.Empty) return false;
            var raw = Principal.FindFirstValue("tenant_id");
            return Guid.TryParse(raw, out var tid) && tid != Guid.Empty;
        }
    }

    // ── Initialisation ──────────────────────────────────────────────────────────

    public async Task InitialiseAsync()
    {
        if (_principal is not null) return; // already resolved — no-op

        var state = await _authStateProvider.GetAuthenticationStateAsync();
        _principal = state.User;

        // Populate slug accessor (X-Tenant-Slug header on all API requests)
        _slugAccessor.Slug =
            _principal.FindFirstValue("tenant_slug") ?? string.Empty;

        // Populate bearer token accessor (Authorization: Bearer header)
        // The access_token is copied into the cookie principal during /signin-oidc.
        _tokenAccessor.Token =
            _principal.FindFirstValue("urn:oidc:access_token")
         ?? _principal.FindFirstValue("access_token");

        // Populate AllowedBusinessUnitIds.
        // Phase 1: "allowed_bus" claim not yet emitted (issue #44 unresolved).
        // Fall back to the single bu_id claim so AllowedBusinessUnitIds always
        // has at least one entry when the user is authenticated.
        var dapClaim = _principal.FindFirst("allowed_bus");
        if (dapClaim is not null && !string.IsNullOrWhiteSpace(dapClaim.Value))
        {
            AllowedBusinessUnitIds = dapClaim.Value
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
                .Where(g => g != Guid.Empty)
                .ToList()
                .AsReadOnly();
        }
        else
        {
            var buId = BusinessUnitId; // reads bu_id claim via property
            AllowedBusinessUnitIds = buId != Guid.Empty
                ? new List<Guid> { buId }.AsReadOnly()
                : Array.Empty<Guid>();
        }
    }
}