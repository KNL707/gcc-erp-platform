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
/// Reads OpenIddict claims from AuthenticationState for the tenant Web app.
/// Scoped per-circuit in Blazor Server.
/// </summary>
public sealed class BlazorCurrentUserContext : ICurrentUserContext
{
    private readonly AuthenticationStateProvider _authStateProvider;
    private ClaimsPrincipal? _principal;

    public BlazorCurrentUserContext(AuthenticationStateProvider authStateProvider)
        => _authStateProvider = authStateProvider;

    private ClaimsPrincipal Principal => _principal ?? new ClaimsPrincipal();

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

    public bool IsInRole(string role) => Principal.IsInRole(role);

    public bool IsResolved =>
        Principal.Identity?.IsAuthenticated == true
        && UserId != Guid.Empty
        && TenantId.Value != Guid.Empty;

    public async Task InitialiseAsync()
    {
        _principal = (await _authStateProvider.GetAuthenticationStateAsync()).User;
    }
}
