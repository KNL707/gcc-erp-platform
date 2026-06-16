using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using System.Security.Claims;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IESEnterprise.Api.Pages;

/// <summary>
/// Handles the login form shown when the OpenIddict authorization endpoint
/// redirects unauthenticated users to /connect/login.
///
/// Flow:
///   GET  /connect/login?returnUrl=/connect/authorize?... → show form
///   POST /connect/login                                  → validate credentials
///     → success: redirect back to /connect/authorize (completes code flow)
///     → failure: re-show form with error message
/// </summary>
public sealed class LoginModel : PageModel
{
    private readonly IUserRepository _userRepo;
    private readonly IApplicationRoleRepository _roleRepo;

    public LoginModel(IUserRepository userRepo, IApplicationRoleRepository roleRepo)
    {
        _userRepo = userRepo;
        _roleRepo = roleRepo;
    }

    // ── Bound properties ──────────────────────────────────────────────────────
    [BindProperty] public string Email        { get; set; } = "";
    [BindProperty] public string Password     { get; set; } = "";
    [BindProperty] public string ReturnUrl    { get; set; } = "/connect/authorize";
    public           string? ErrorMessage     { get; set; }

    // ── GET ───────────────────────────────────────────────────────────────────
    public IActionResult OnGet(string? returnUrl)
    {
        ReturnUrl = returnUrl ?? "/connect/authorize";
        return Page();
    }

    // ── POST ──────────────────────────────────────────────────────────────────
    public async Task<IActionResult> OnPostAsync()
    {
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Email and password are required.";
            return Page();
        }

        // ── Resolve tenant from email (Phase 1: demo tenant hardcoded) ────────
        // Production: look up tenant by OwnerEmail or domain in platform.Tenants.
        var tenantId = new TenantId(Guid.Parse("43310732-92cd-4953-afb7-17c34e30838e"));

        // ── Load user ─────────────────────────────────────────────────────────
        var user = await _userRepo.FindByEmailAsync(Email.Trim().ToLowerInvariant(), tenantId);
        if (user is null)
        {
            ErrorMessage = "Invalid email or password.";
            return Page();
        }

        // ── Verify password ───────────────────────────────────────────────────
        if (!VerifyPassword(Password, user.PasswordCredential.Hash))
        {
            ErrorMessage = "Invalid email or password.";
            return Page();
        }

        if (!user.IsActive)
        {
            ErrorMessage = "Your account has been deactivated. Contact your administrator.";
            return Page();
        }

        // ── Build claims principal ────────────────────────────────────────────
        var primaryRole = user.RoleAssignments.FirstOrDefault();

        var identity = new ClaimsIdentity(
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
            Claims.Name,
            Claims.Role);

        identity.AddClaim(new Claim(Claims.Subject,  user.Id.Value.ToString())
            .SetDestinations(Destinations.AccessToken, Destinations.IdentityToken));
        identity.AddClaim(new Claim(Claims.Email,    user.Email)
            .SetDestinations(Destinations.AccessToken, Destinations.IdentityToken));
        identity.AddClaim(new Claim(Claims.Name,     user.FullName)
            .SetDestinations(Destinations.AccessToken, Destinations.IdentityToken));

        identity.AddClaim(new Claim("tenant_id",   tenantId.Value.ToString())
            .SetDestinations(Destinations.AccessToken));
        identity.AddClaim(new Claim("tenant_slug", "demo")
            .SetDestinations(Destinations.AccessToken));

        // Note: bu_id is now derived from DataAccessPolicies, not UserRoleAssignment
        var buId = user.DataAccessPolicies.FirstOrDefault()?.DataAccessPolicyId.Value ?? Guid.Empty;
        identity.AddClaim(new Claim("bu_id", buId.ToString())
            .SetDestinations(Destinations.AccessToken));

        foreach (var ra in user.RoleAssignments)
            identity.AddClaim(new Claim(Claims.Role, ra.RoleId.Value.ToString())
                .SetDestinations(Destinations.AccessToken));

        var principal = new ClaimsPrincipal(identity);
        principal.SetScopes(Scopes.OpenId, Scopes.Profile, Scopes.Email, Scopes.Roles);
        principal.SetResources("IESEnterprise");

        // ── Sign in to OpenIddict — this issues the authorization code ────────
        return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    // ── Password verification ─────────────────────────────────────────────────
    // Phase 1: SHA256. Replace with ASP.NET Core PasswordHasher in production.
    private static bool VerifyPassword(string password, string storedHash)
    {
        var computed = Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(password)));
        return computed == storedHash;
    }
}
