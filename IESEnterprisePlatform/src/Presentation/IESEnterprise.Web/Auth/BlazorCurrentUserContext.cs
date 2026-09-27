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
    IReadOnlyList<string> Permissions { get; }        
    bool HasPermission(string permission);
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
/// Expected claims (emitted by OpenIddictEndpoints.cs):
///   sub          → UserId (Guid)
///   tenant_id    → TenantId (Guid)
///   tenant_slug  → TenantSlug (string)
///   bu_id        → Primary active BusinessUnitId (Guid) — from DataAccessPolicy
///   allowed_bus  → Comma-separated Guids of all accessible BUs (optional)
///   name         → DisplayName
///   email        → Email
///   role         → One or more role NAME strings (e.g. "EnterpriseAdministrator")
///
/// IsInRole() design note:
///   ClaimsPrincipal.IsInRole(string) reads claims whose TYPE matches the
///   identity's roleType — which is the SHORT string "role" (Claims.Role /
///   OpenIddictConstants.Claims.Role) when the ClaimsIdentity is constructed
///   with roleType: Claims.Role (as done in OpenIddictEndpoints).
///
///   However, when the cookie/OIDC middleware reconstructs the principal from
///   the token, it may re-map "role" to the long WS-Federation URI
///   ClaimTypes.Role = "http://schemas.microsoft.com/ws/2008/06/identity/claims/role".
///
///   To be safe against both mappings we implement IsInRole ourselves by
///   searching ALL role-related claim types rather than delegating to
///   Principal.IsInRole() which only checks the identity's registered roleType.
/// </summary>
public sealed class BlazorCurrentUserContext : ICurrentUserContext
{
    // Both claim type strings that may carry role values depending on which
    // middleware layer reconstructed the principal.
    private static readonly string[] RoleClaimTypes =
    [
        "role",                                                                          // OpenIddict short form
        ClaimTypes.Role,                                                                 // WS-Federation long URI
        "http://schemas.microsoft.com/ws/2008/06/identity/claims/role"                  // explicit long URI (belt + braces)
    ];

    private readonly AuthenticationStateProvider _authStateProvider;
    private readonly BearerTokenAccessor _tokenAccessor;
    private ClaimsPrincipal? _principal;

    public BlazorCurrentUserContext(
        AuthenticationStateProvider authStateProvider,
        BearerTokenAccessor tokenAccessor)
    {
        _authStateProvider = authStateProvider;
        _tokenAccessor = tokenAccessor;
    }

    // ── Synchronous principal access ──────────────────────────────────────────
    // Safe inside Blazor's synchronous component lifecycle when called after
    // InitialiseAsync() has been awaited (e.g. in OnInitializedAsync).
    private ClaimsPrincipal Principal =>
        _principal ?? new ClaimsPrincipal(new ClaimsIdentity());

    // ── ICurrentUserContext ───────────────────────────────────────────────────

    public Guid UserId
    {
        get
        {
            var sub = Principal.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? Principal.FindFirstValue("sub");
            return Guid.TryParse(sub, out var id) ? id : Guid.Empty;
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

    public IReadOnlyList<Guid> AllowedBusinessUnitIds { get; private set; } =
        Array.Empty<Guid>();

    public IReadOnlyList<string> Permissions { get; private set; } = Array.Empty<string>();   // ← ADD

    public bool HasPermission(string permission)
    {
        if (string.IsNullOrWhiteSpace(permission)) return false;

        // Universal superadmin match — mirrors PermissionSet.Satisfies() server-side.
        // Without this, a role holding only the literal "*:*" permission fails every
        // specific check (e.g. "Opportunity:Read") because "*:*" != "Opportunity:*".
        if (Permissions.Contains("*:*", StringComparer.OrdinalIgnoreCase))
            return true;

        var parts = permission.Split(':');
        if (parts.Length == 2)
        {
            var wildcard = $"{parts[0]}:*";
            if (Permissions.Contains(wildcard, StringComparer.OrdinalIgnoreCase))
                return true;
        }

        return Permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);
    }


    public string DisplayName =>
        Principal.FindFirstValue(ClaimTypes.Name)
     ?? Principal.FindFirstValue("name")
     ?? "Unknown";

    public string Email =>
        Principal.FindFirstValue(ClaimTypes.Email)
     ?? Principal.FindFirstValue("email")
     ?? string.Empty;

    public IReadOnlyList<string> Roles
    {
        get
        {
            // Collect from all possible role claim type strings — see class doc.
            return RoleClaimTypes
                .SelectMany(type => Principal.FindAll(type))
                .Select(c => c.Value)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList()
                .AsReadOnly();
        }
    }

    /// <summary>
    /// Role-name check that works regardless of which claim type string the
    /// middleware used to store the role claim. Checks all known role claim
    /// type URIs rather than delegating to Principal.IsInRole() which only
    /// checks the identity's registered roleType and silently misses claims
    /// stored under a different type URI.
    /// </summary>
    public bool IsInRole(string role) =>
        RoleClaimTypes.Any(type =>
            Principal.FindAll(type)
                     .Any(c => string.Equals(c.Value, role, StringComparison.OrdinalIgnoreCase)));

    public bool IsResolved =>
        Principal.Identity?.IsAuthenticated == true
        && UserId != Guid.Empty
        && TenantId.Value != Guid.Empty;

    /// <summary>
    /// Called once from MainLayout.OnInitializedAsync (after RendererInfo.IsInteractive
    /// guard) to eagerly resolve the principal and populate AllowedBusinessUnitIds.
    /// Must be awaited before any property or ApiClient call on this instance.
    /// </summary>
    public async Task InitialiseAsync()
    {
        _principal = (await _authStateProvider.GetAuthenticationStateAsync()).User;

        // Populate AllowedBusinessUnitIds from the "allowed_bus" claim.
        // This claim is a comma-separated list of Guid strings emitted by
        // OpenIddictEndpoints when the user has DataAccessPolicies with explicit BU lists.
        // If the claim is absent (unrestricted "All Access" policy), the list is empty
        // and MainLayout falls back to the single bu_id claim value.
        _tokenAccessor.Token = _principal.FindFirstValue("urn:oidc:access_token");

        var allowedBusClaim = _principal?.FindFirst("allowed_bus");

        if (allowedBusClaim is not null && !string.IsNullOrWhiteSpace(allowedBusClaim.Value))
        {
            AllowedBusinessUnitIds = allowedBusClaim.Value
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(s => Guid.TryParse(s, out _))
                .Select(Guid.Parse)
                .ToList()
                .AsReadOnly();
        }
        else
        {
            // Fallback: populate from the primary bu_id claim so that
            // AllowedBusinessUnitIds always has at least one entry when authenticated.
            var buIdClaim = _principal?.FindFirst("bu_id");
            if (buIdClaim is not null && Guid.TryParse(buIdClaim.Value, out var buId)
                && buId != Guid.Empty)
            {
                AllowedBusinessUnitIds = new List<Guid> { buId }.AsReadOnly();
            }
            else
            {
                AllowedBusinessUnitIds = Array.Empty<Guid>();
            }
        }

        var permissionsClaim = _principal?.FindFirst("permissions");
        Permissions = permissionsClaim is not null && !string.IsNullOrWhiteSpace(permissionsClaim.Value)
            ? permissionsClaim.Value
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList()
                .AsReadOnly()
            : Array.Empty<string>();
    }
}