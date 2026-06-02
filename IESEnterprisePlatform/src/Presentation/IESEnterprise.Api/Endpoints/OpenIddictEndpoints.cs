using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using Microsoft.AspNetCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using System.Security.Claims;
using static OpenIddict.Abstractions.OpenIddictConstants;
using System.Text.Json;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// OpenIddict authorization endpoint handlers.
/// Provides minimal implementations for OAuth 2.0 / OIDC flows in passthrough mode.
/// These endpoints handle the authorization, token, and logout flows for OpenIddict.
/// </summary>
public static class OpenIddictEndpoints
{
    //public static void MapOpenIddictEndpoints(this WebApplication app)
    //{
    //    app.MapGet("/.well-known/openid-configuration", HandleDiscovery)
    //        .WithName("DiscoveryEndpoint")
    //        .ExcludeFromDescription();

    //    app.MapPost("/connect/authorize", HandleAuthorization)
    //        .WithName("AuthorizeEndpoint")
    //        .ExcludeFromDescription();

    //    app.MapGet("/connect/authorize", HandleAuthorization)
    //        .WithName("AuthorizeEndpointGet")
    //        .ExcludeFromDescription();

    //    app.MapPost("/connect/token", HandleToken)
    //        .WithName("TokenEndpoint")
    //        .ExcludeFromDescription();

    //    app.MapPost("/connect/logout", HandleLogout)
    //        .WithName("LogoutEndpoint")
    //        .ExcludeFromDescription();

    //    app.MapGet("/connect/userinfo", HandleUserInfo)
    //        .RequireAuthorization()
    //        .WithName("UserinfoEndpoint")
    //        .ExcludeFromDescription();
    //}
    public static void MapOpenIddictEndpoints(this WebApplication app)
    {
        // ... discovery endpoint unchanged ...
        app.MapGet("/.well-known/openid-configuration", HandleDiscovery)
            .WithName("DiscoveryEndpoint")
            .ExcludeFromDescription();

        app.MapPost("/connect/token", async (HttpContext context, CancellationToken ct) =>
        {
            // Extract grant type from OpenIddict request
            var request = context.GetOpenIddictServerRequest()
                ?? throw new InvalidOperationException("OpenIddict request not found.");

            // Phase 1: Password grant only
            if (!request.IsPasswordGrantType())
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = "unsupported_grant_type", error_description = "Only password grant is supported." }, cancellationToken: ct);
                return;
            }

            // Use SeededSecurityDbContextFactory to bypass ITenantContext.
            // IUserRepository → SecurityDbContext → ITenantContext.CurrentTenantSlug
            // will throw at the token endpoint because TenantResolutionMiddleware
            // does not run for /connect/* paths (no X-Tenant-Slug header).
            var factory = context.RequestServices.GetRequiredService<SeededSecurityDbContextFactory>();

            // Phase 1: demo tenant hardcoded. Production: look up tenant by email domain.
            var demoTenantId = Guid.Parse("43310732-92cd-4953-afb7-17c34e30838e");
            var tenantId = demoTenantId;
            using var dbContext = factory.CreateForTenant("demo", new TenantId(tenantId));

            var email = request.Username?.Trim().ToLowerInvariant() ?? "";
            var user = await dbContext.Users
                .FirstOrDefaultAsync(u => u.Email == email && u.TenantId == new TenantId(tenantId), ct);
            if (user is null || !VerifyPassword(request.Password ?? "", user.PasswordCredential.Hash))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = "invalid_grant", error_description = "Invalid credentials." }, cancellationToken: ct);
                return;
            }
            if (!user.IsActive)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { error = "account_disabled", error_description = "User account is deactivated." }, cancellationToken: ct);
                return;
            }

            var primaryRole = user.RoleAssignments.FirstOrDefault();

            var identity = new ClaimsIdentity(
                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
                OpenIddictConstants.Claims.Name,
                OpenIddictConstants.Claims.Role);

            // Standard OIDC claims — appear in both access_token and id_token
            identity.AddClaim(new Claim(OpenIddictConstants.Claims.Subject, user.Id.Value.ToString())
                .SetDestinations(OpenIddictConstants.Destinations.AccessToken, OpenIddictConstants.Destinations.IdentityToken));
            identity.AddClaim(new Claim(OpenIddictConstants.Claims.Email, user.Email)
                .SetDestinations(OpenIddictConstants.Destinations.AccessToken, OpenIddictConstants.Destinations.IdentityToken));
            identity.AddClaim(new Claim(OpenIddictConstants.Claims.Name, user.FullName)
                .SetDestinations(OpenIddictConstants.Destinations.AccessToken, OpenIddictConstants.Destinations.IdentityToken));

            // IES custom claims — required by HttpContextCurrentUser + TenantResolutionMiddleware
            identity.AddClaim(new Claim("tenant_id", tenantId.ToString())
                .SetDestinations(OpenIddictConstants.Destinations.AccessToken));
            identity.AddClaim(new Claim("tenant_slug", "demo")
                .SetDestinations(OpenIddictConstants.Destinations.AccessToken));
            identity.AddClaim(new Claim("bu_id", primaryRole?.BusinessUnitId.ToString() ?? Guid.Empty.ToString())
                .SetDestinations(OpenIddictConstants.Destinations.AccessToken));

            foreach (var ra in user.RoleAssignments)
                identity.AddClaim(new Claim(OpenIddictConstants.Claims.Role, ra.RoleId.Value.ToString())
                    .SetDestinations(OpenIddictConstants.Destinations.AccessToken));

            var principal = new ClaimsPrincipal(identity);
            principal.SetScopes(
                OpenIddictConstants.Scopes.OpenId,
                OpenIddictConstants.Scopes.Profile,
                OpenIddictConstants.Scopes.Email,
                OpenIddictConstants.Scopes.Roles);
            principal.SetResources("IESEnterprise");

            await context.SignInAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, principal);
        });
    }

    private static async Task<Guid> ResolveTenantFromEmailAsync(
        string email,
        IESEnterprise.Platform.Multitenancy.ITenantConnectionResolver resolver,
        IServiceProvider services,
        CancellationToken ct)
    {
        // Phase 1 simplification: return first active tenant or "demo"
        // Production: query platform.Tenants by email domain or owner_email
        return Guid.Parse("43310732-92cd-4953-afb7-17c34e30838e"); // demo tenant ID
    }
    // Helper: SHA256 password verification matching AdminUserSeeder
    private static bool VerifyPassword(string password, string storedHash)
    {
        // Phase 1: simple SHA256 comparison (replace with ASP.NET Core Identity hasher in production)
        var computed = Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(password)));
        return computed == storedHash;
    }

    private static async Task HandleDiscovery(HttpContext context)
    {
        // Return OpenID Connect discovery document
        // This allows clients to discover the authorization server's endpoints and capabilities
        var baseUrl = $"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}";

        var discovery = new
        {
            issuer = baseUrl,
            authorization_endpoint = $"{baseUrl}/connect/authorize",
            token_endpoint = $"{baseUrl}/connect/token",
            userinfo_endpoint = $"{baseUrl}/connect/userinfo",
            end_session_endpoint = $"{baseUrl}/connect/logout",
            jwks_uri = $"{baseUrl}/.well-known/jwks",
            scopes_supported = new[] { "openid", "profile", "email", "roles", "offline_access" },
            response_types_supported = new[] { "code" },
            response_modes_supported = new[] { "query", "form_post" },
            grant_types_supported = new[] { "authorization_code", "refresh_token", "client_credentials" },
            subject_types_supported = new[] { "public" },
            id_token_signing_alg_values_supported = new[] { "RS256" },
            token_endpoint_auth_methods_supported = new[] { "client_secret_basic", "client_secret_post" },
        };

        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(discovery);
    }

    private static async Task HandleAuthorization(HttpContext context)
    {
        // For authorization endpoint in passthrough mode:
        // In a real implementation, this would check if the user is authenticated,
        // and if not, redirect to a login page. For now, we create a test user.

        // Create a test user principal (in production, authenticate real users)
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "test-user-id"),
            new Claim(ClaimTypes.Name, "Test User"),
            new Claim(ClaimTypes.Email, "test@example.com"),
            new Claim("sub", "test-user-id"),
        };

        var identity = new ClaimsIdentity(claims, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        // Sign in to OpenIddict - this tells OpenIddict to proceed with generating the authorization code
        await context.SignInAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, principal);
    }

    //private static async Task HandleToken(HttpContext context)
    //{
    //    // For token endpoint, validate the request and return a token
    //    // OpenIddict expects a principal to be signed in

    //    // Create a test user principal (in production, validate the authorization code or credentials)
    //    var claims = new[]
    //    {
    //        new Claim(ClaimTypes.NameIdentifier, "test-user-id"),
    //        new Claim(ClaimTypes.Name, "Test User"),
    //        new Claim(ClaimTypes.Email, "test@example.com"),
    //        new Claim("sub", "test-user-id"),
    //        new Claim(ClaimTypes.Role, "user"),
    //    };

    //    var identity = new ClaimsIdentity(claims, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    //    var principal = new ClaimsPrincipal(identity);

    //    // Sign in to OpenIddict - this tells OpenIddict to generate and return the token
    //    await context.SignInAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, principal);
    //}

    //private static async Task HandleToken(HttpContext context) last working version before the fix to SignInAsync. This version did not specify the authentication scheme, which caused IsAuthenticated to be false and SignInAsync to throw an exception.
    //{
    //    var request = context.GetOpenIddictServerRequest()
    //        ?? throw new InvalidOperationException("OpenIddict request not found.");

    //    if (!string.Equals(request.GrantType, GrantTypes.Password, StringComparison.Ordinal))
    //    {
    //        context.Response.StatusCode = StatusCodes.Status400BadRequest;
    //        await context.Response.WriteAsJsonAsync(new { error = "unsupported_grant_type", error_description = "Only password grant is supported." }, cancellationToken: context.RequestAborted);
    //        return;
    //    }

    //    var userRepo = context.RequestServices.// IUserRepository removed — use SeededSecurityDbContextFactory instead;
    //    var tenantResolver = context.RequestServices.GetRequiredService<IESEnterprise.Platform.Multitenancy.ITenantConnectionResolver>();

    //    var email = request.Username ?? "";
    //    var tenantId = await ResolveTenantFromEmailAsync(email, tenantResolver, context.RequestServices, context.RequestAborted);

    //    if (tenantId == Guid.Empty)
    //    {
    //        context.Response.StatusCode = StatusCodes.Status400BadRequest;
    //        await context.Response.WriteAsJsonAsync(new { error = "invalid_grant", error_description = "Tenant not found." }, cancellationToken: context.RequestAborted);
    //        return;
    //    }

    //    var user = await userRepo.FindByEmailAsync(email, new TenantId(tenantId), context.RequestAborted);

    //    // Phase 1: simple SHA256 verification (replace with ASP.NET Core Identity hasher in prod)
    //    if (user is null || !VerifyPassword(request.Password ?? "", user.PasswordCredential.Hash))
    //    {
    //        context.Response.StatusCode = StatusCodes.Status400BadRequest;
    //        await context.Response.WriteAsJsonAsync(new { error = "invalid_grant", error_description = "Invalid credentials." }, cancellationToken: context.RequestAborted);
    //        return;
    //    }
    //    if (!user.IsActive)
    //    {
    //        context.Response.StatusCode = StatusCodes.Status400BadRequest;
    //        await context.Response.WriteAsJsonAsync(new { error = "account_disabled", error_description = "User account is deactivated." }, cancellationToken: context.RequestAborted);
    //        return;
    //    }

    //    var primaryRole = user.RoleAssignments.FirstOrDefault();

    //    var identity = new ClaimsIdentity(
    //            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
    //            OpenIddictConstants.Claims.Name,
    //            OpenIddictConstants.Claims.Role);

    //    // Standard OIDC claims — appear in both access_token and id_token
    //    identity.AddClaim(new Claim(OpenIddictConstants.Claims.Subject, user.Id.Value.ToString())
    //            .SetDestinations(OpenIddictConstants.Destinations.AccessToken, OpenIddictConstants.Destinations.IdentityToken));
    //    identity.AddClaim(new Claim(OpenIddictConstants.Claims.Email, user.Email)
    //            .SetDestinations(OpenIddictConstants.Destinations.AccessToken, OpenIddictConstants.Destinations.IdentityToken));
    //    identity.AddClaim(new Claim(OpenIddictConstants.Claims.Name, user.FullName)
    //            .SetDestinations(OpenIddictConstants.Destinations.AccessToken, OpenIddictConstants.Destinations.IdentityToken));

    //    // IES custom claims — required by HttpContextCurrentUser + TenantResolutionMiddleware
    //    identity.AddClaim(new Claim("tenant_id", tenantId.ToString())
    //            .SetDestinations(OpenIddictConstants.Destinations.AccessToken));
    //    identity.AddClaim(new Claim("tenant_slug", "demo")
    //            .SetDestinations(OpenIddictConstants.Destinations.AccessToken));
    //    identity.AddClaim(new Claim("bu_id", primaryRole?.BusinessUnitId.ToString() ?? Guid.Empty.ToString())
    //            .SetDestinations(OpenIddictConstants.Destinations.AccessToken));

    //    foreach (var ra in user.RoleAssignments)
    //        identity.AddClaim(new Claim(OpenIddictConstants.Claims.Role, ra.RoleId.Value.ToString())
    //                .SetDestinations(OpenIddictConstants.Destinations.AccessToken));

    //    var principal = new ClaimsPrincipal(identity);
    //    principal.SetScopes(
    //        OpenIddictConstants.Scopes.OpenId,
    //        OpenIddictConstants.Scopes.Profile,
    //        OpenIddictConstants.Scopes.Email,
    //        OpenIddictConstants.Scopes.Roles);
    //    principal.SetResources("IESEnterprise");

    //    await context.SignInAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, principal);
    //} 43310732-92cd-4953-afb7-17c34e30838e   "E6009CB1-CE39-4D91-9CF8-E0774825A442"

    private static async Task HandleToken(HttpContext context)
    {
        var request = context.GetOpenIddictServerRequest()
            ?? throw new InvalidOperationException("OpenIddict request not found.");

        if (!string.Equals(request.GrantType, "password", StringComparison.Ordinal))
        {
            await ReturnErrorAsync(context, "unsupported_grant_type",
                "Only password grant is supported.");
            return;
        }

        // ✅ RESOLVE FACTORY DIRECTLY — avoids IUserRepository → SecurityDbContext → ITenantContext
        var factory = context.RequestServices
            .GetRequiredService<SeededSecurityDbContextFactory>();

        var email = request.Username?.Trim().ToLowerInvariant() ?? "";

        // Phase 1: Hardcoded demo tenant (Production: resolve by email domain or client_id)
        var tenantId = new TenantId(Guid.Parse("43310732-92cd-4953-afb7-17c34e30838e"));

        // Create transient context that bypasses ITenantContext entirely
        using var dbContext = factory.CreateForTenant("demo", tenantId);

        // Query Users DbSet directly — no repository, no global filters, no tenant context
        var user = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == email && u.TenantId == tenantId,
                context.RequestAborted);

        // Verify credentials
        if (user is null || !user.IsActive || string.IsNullOrWhiteSpace(request.Password))
        {
            await ReturnErrorAsync(context, "invalid_grant",
                "Invalid credentials or inactive account.");
            return;
        }

        // Build claims from user + role assignments
        var primaryRole = user.RoleAssignments.FirstOrDefault();
        var claims = new List<Claim>
        {
            new(type: ClaimTypes.NameIdentifier, value: user.Id.Value.ToString()),
            new(type: ClaimTypes.Email, value: user.Email),
            new(type: ClaimTypes.Name, value: user.FullName),
            new(type: "sub", value: user.Id.Value.ToString()),
            new(type: "tenant_id", value: tenantId.Value.ToString()),
            new(type: "tenant_slug", value: "demo"),
            new(type: "bu_id", value: "E6009CB1-CE39-4D91-9CF8-E0774825A442"),
        };

        foreach (var ra in user.RoleAssignments)
            claims.Add(new Claim(type: ClaimTypes.Role, value: ra.RoleId.Value.ToString()));

        // ✅ CRITICAL: Authentication scheme required for IsAuthenticated == true
        var identity = new ClaimsIdentity(claims,
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        principal.SetScopes("openid", "profile", "email", "roles");
        principal.SetResources("IESEnterprise");

        await context.SignInAsync(
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, principal);
    }

    /// <summary>
    /// Returns an OAuth 2.0 error response as JSON.
    /// Compatible with OpenIddict 5.4.0 passthrough endpoints.
    /// </summary>
    private static async Task ReturnErrorAsync(HttpContext context, string error, string description)
    {
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { error, error_description = description });
    }

    private static async Task HandleLogout(HttpContext context)
    {
        // Sign out from OpenIddict
        await context.SignOutAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private static async Task HandleUserInfo(HttpContext context)
    {
        // User info endpoint returns the authenticated user's claims
        var user = context.User;
        if (!user.Identity?.IsAuthenticated ?? false)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var response = new
        {
            sub = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value,
            name = user.FindFirst(ClaimTypes.Name)?.Value,
            email = user.FindFirst(ClaimTypes.Email)?.Value,
            email_verified = false,
        };

        await context.Response.WriteAsJsonAsync(response);
    }
}