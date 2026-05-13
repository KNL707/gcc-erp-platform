using Microsoft.AspNetCore.Authentication;
using OpenIddict.Server.AspNetCore;
using System.Security.Claims;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// OpenIddict authorization endpoint handlers.
/// Provides minimal implementations for OAuth 2.0 / OIDC flows in passthrough mode.
/// These endpoints handle the authorization, token, and logout flows for OpenIddict.
/// </summary>
public static class OpenIddictEndpoints
{
    public static void MapOpenIddictEndpoints(this WebApplication app)
    {
        app.MapGet("/.well-known/openid-configuration", HandleDiscovery)
            .WithName("DiscoveryEndpoint")
            .ExcludeFromDescription();

        app.MapPost("/connect/authorize", HandleAuthorization)
            .WithName("AuthorizeEndpoint")
            .ExcludeFromDescription();

        app.MapGet("/connect/authorize", HandleAuthorization)
            .WithName("AuthorizeEndpointGet")
            .ExcludeFromDescription();

        app.MapPost("/connect/token", HandleToken)
            .WithName("TokenEndpoint")
            .ExcludeFromDescription();

        app.MapPost("/connect/logout", HandleLogout)
            .WithName("LogoutEndpoint")
            .ExcludeFromDescription();

        app.MapGet("/connect/userinfo", HandleUserInfo)
            .RequireAuthorization()
            .WithName("UserinfoEndpoint")
            .ExcludeFromDescription();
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

    private static async Task HandleToken(HttpContext context)
    {
        // For token endpoint, validate the request and return a token
        // OpenIddict expects a principal to be signed in

        // Create a test user principal (in production, validate the authorization code or credentials)
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "test-user-id"),
            new Claim(ClaimTypes.Name, "Test User"),
            new Claim(ClaimTypes.Email, "test@example.com"),
            new Claim("sub", "test-user-id"),
            new Claim(ClaimTypes.Role, "user"),
        };

        var identity = new ClaimsIdentity(claims, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        // Sign in to OpenIddict - this tells OpenIddict to generate and return the token
        await context.SignInAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, principal);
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
