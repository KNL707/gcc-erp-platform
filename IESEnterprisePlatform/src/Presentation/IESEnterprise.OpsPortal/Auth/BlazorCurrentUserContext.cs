using System.Security.Claims;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.AspNetCore.Components.Authorization;

namespace IESEnterprise.OpsPortal.Auth;

/// <summary>
/// Implements ICurrentUserContext by reading the authenticated user's claims.
/// Claims are populated by OpenIddict after the OIDC authorization code flow completes.
///
/// Expected claims (set by OpenIddict server on the IDP side):
///   sub          → UserId (Guid)
///   tenant_id    → TenantId (Guid)
///   tenant_slug  → TenantSlug (string)
///   bu_id        → Active BusinessUnitId (Guid) — from active RoleAssignment
///   name         → DisplayName
///   email        → Email
///   role         → one or more role names
/// </summary>
public sealed class BlazorCurrentUserContext : ICurrentUserContext
{
    private readonly AuthenticationStateProvider _authStateProvider;
    private ClaimsPrincipal? _principal;

    public BlazorCurrentUserContext(AuthenticationStateProvider authStateProvider)
    {
        _authStateProvider = authStateProvider;
    }

    private async Task<ClaimsPrincipal> GetPrincipalAsync()
    {
        if (_principal is not null) return _principal;
        var state = await _authStateProvider.GetAuthenticationStateAsync();
        _principal = state.User;
        return _principal;
    }

    // Synchronous helpers — safe inside Blazor's synchronous component lifecycle
    // when called after the component has awaited authentication state.
    private ClaimsPrincipal Principal => _principal ?? ClaimsPrincipal.Current ?? new ClaimsPrincipal();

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

    public bool IsInRole(string role) =>
        Principal.IsInRole(role);

    public bool IsResolved =>
        Principal.Identity?.IsAuthenticated == true
        && UserId != Guid.Empty
        && TenantId.Value != Guid.Empty;

    /// <summary>
    /// Called once from App.razor OnInitializedAsync to eagerly resolve the principal.
    /// Avoids async calls inside property getters throughout the component tree.
    /// </summary>
    public async Task InitialiseAsync()
    {
        _principal = (await _authStateProvider.GetAuthenticationStateAsync()).User;
    }
}
