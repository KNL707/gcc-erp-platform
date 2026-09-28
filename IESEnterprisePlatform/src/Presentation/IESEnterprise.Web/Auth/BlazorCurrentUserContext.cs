using System.Security.Claims;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.AspNetCore.Components.Authorization;

namespace IESEnterprise.Web.Auth;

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
/// Claims-based current user. InitialiseAsync MUST run before ApiClient calls.
/// Sets BearerTokenAccessor + TenantSlugAccessor so ApiClient can attach headers.
/// </summary>
public sealed class BlazorCurrentUserContext : ICurrentUserContext
{
    private static readonly string[] RoleClaimTypes =
    [
        "role",
        ClaimTypes.Role,
        "http://schemas.microsoft.com/ws/2008/06/identity/claims/role"
    ];

    private readonly AuthenticationStateProvider _authStateProvider;
    private readonly BearerTokenAccessor _tokenAccessor;
    private readonly TenantSlugAccessor _slugAccessor;
    private ClaimsPrincipal? _principal;

    public BlazorCurrentUserContext(
        AuthenticationStateProvider authStateProvider,
        BearerTokenAccessor tokenAccessor,
        TenantSlugAccessor slugAccessor)
    {
        _authStateProvider = authStateProvider;
        _tokenAccessor = tokenAccessor;
        _slugAccessor = slugAccessor;
    }

    private ClaimsPrincipal Principal =>
        _principal ?? new ClaimsPrincipal(new ClaimsIdentity());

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

    public IReadOnlyList<string> Permissions { get; private set; } = Array.Empty<string>();

    public bool HasPermission(string permission)
    {
        if (string.IsNullOrWhiteSpace(permission)) return false;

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

    public IReadOnlyList<string> Roles =>
        RoleClaimTypes
            .SelectMany(type => Principal.FindAll(type))
            .Select(c => c.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList()
            .AsReadOnly();

    public bool IsInRole(string role) =>
        RoleClaimTypes.Any(type =>
            Principal.FindAll(type)
                     .Any(c => string.Equals(c.Value, role, StringComparison.OrdinalIgnoreCase)));

    public bool IsResolved =>
        Principal.Identity?.IsAuthenticated == true
        && UserId != Guid.Empty
        && TenantId.Value != Guid.Empty;

    public async Task InitialiseAsync()
    {
        _principal = (await _authStateProvider.GetAuthenticationStateAsync()).User;

        // X-Tenant-Slug on every ApiClient request
        _slugAccessor.Slug =
            _principal.FindFirstValue("tenant_slug") ?? string.Empty;

        // Authorization: Bearer — claim name varies by OIDC cookie reconstruction path
        _tokenAccessor.Token =
            _principal.FindFirstValue("urn:oidc:access_token")
         ?? _principal.FindFirstValue("access_token");

        var allowedBusClaim = _principal.FindFirst("allowed_bus");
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
            var buIdClaim = _principal.FindFirst("bu_id");
            if (buIdClaim is not null && Guid.TryParse(buIdClaim.Value, out var buId) && buId != Guid.Empty)
                AllowedBusinessUnitIds = new List<Guid> { buId }.AsReadOnly();
            else
                AllowedBusinessUnitIds = Array.Empty<Guid>();
        }

        var permissionsClaim = _principal.FindFirst("permissions");
        Permissions = permissionsClaim is not null && !string.IsNullOrWhiteSpace(permissionsClaim.Value)
            ? permissionsClaim.Value
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList()
                .AsReadOnly()
            : Array.Empty<string>();
    }
}
