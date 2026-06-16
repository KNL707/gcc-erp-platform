using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using System.Security.Claims;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// OpenIddict token endpoint handler — password grant only (Phase 1).
///
/// Key architectural decisions:
///   1. Uses SeededSecurityDbContextFactory instead of IUserRepository.
///      Reason: /connect/token is excluded from TenantResolutionMiddleware.
///      IUserRepository → SecurityDbContext factory → ITenantContext.CurrentTenantSlug
///      throws InvalidOperationException outside an HTTP request with a resolved tenant.
///      SeededSecurityDbContextFactory constructs the DbContext with a fixed
///      tenant slug/ID, bypassing the middleware entirely.
///
///   2. SetDestinations is called on a NEW Claim object BEFORE AddClaim.
///      Reason: OpenIddict reads Claim.Properties["oi_cl_destinations"] at the
///      moment SignInAsync serialises the token. If SetDestinations is called
///      after AddClaim (chained on the argument expression), the write may be
///      on a different object instance than what the identity stores, silently
///      dropping the claim from the JWT payload. The AC() helper enforces the
///      correct order: construct → set destinations → add to identity.
///
///   3. .Include(u => u.RoleAssignments) is required on the EF query.
///      Reason: lazy loading is not configured. Without Include, RoleAssignments
///      is always an empty list, making primaryRole null and bu_id always Guid.Empty.
/// </summary>
public static class OpenIddictEndpoints
{
    public static void MapOpenIddictEndpoints(this WebApplication app)
    {
        app.MapGet("/.well-known/openid-configuration", HandleDiscovery)
            .WithName("DiscoveryEndpoint")
            .ExcludeFromDescription();

        // ── POST /connect/token — password grant ──────────────────────────────
        app.MapPost("/connect/token", async (HttpContext context, CancellationToken ct) =>
        {
            var request = context.GetOpenIddictServerRequest()
                ?? throw new InvalidOperationException("OpenIddict request not found.");

            if (!request.IsPasswordGrantType())
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(
                    new
                    {
                        error = "unsupported_grant_type",
                        error_description = "Only password grant is supported."
                    },
                    cancellationToken: ct);
                return;
            }

            // ── Load user via SeededSecurityDbContextFactory ──────────────────
            // Do NOT use IUserRepository here — see class-level doc comment #1.
            var factory = context.RequestServices
                .GetRequiredService<SeededSecurityDbContextFactory>();

            var tenantGuid = Guid.Parse("43310732-92cd-4953-afb7-17c34e30838e");
            var tenantIdVo = new TenantId(tenantGuid);

            using var db = factory.CreateForTenant("demo", tenantIdVo);

            var email = request.Username?.Trim().ToLowerInvariant() ?? string.Empty;

            // Include RoleAssignments — lazy loading is not configured (see doc #3)
            //var user = await db.Users
            //    .Include(u => u.RoleAssignments)
            //    .FirstOrDefaultAsync(
            //        u => u.Email == email, ct); // ← Remove  && u.TenantId == tenantIdVo coz tenant resolution is bypassed for this endpoint (see doc #1)
            var user = await db.Users
                .AsNoTracking()
                .IgnoreQueryFilters() // ← Bypass global tenant filter for token endpoint
                .Include(u => u.RoleAssignments)
                .FirstOrDefaultAsync(u => u.Email == email, ct);

            if (user is null || !VerifyPassword(request.Password ?? string.Empty, user.PasswordCredential.Hash))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(
                    new
                    {
                        error = "invalid_grant",
                        error_description = "Invalid credentials."
                    },
                    cancellationToken: ct);
                return;
            }

            if (!user.IsActive)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(
                    new
                    {
                        error = "account_disabled",
                        error_description = "User account is deactivated."
                    },
                    cancellationToken: ct);
                return;
            }

            // ── Build claims identity ─────────────────────────────────────────
            var identity = new ClaimsIdentity(
                authenticationType: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
                nameType: Claims.Name,
                roleType: Claims.Role);

            // ── AC helper: construct claim with destinations BEFORE AddClaim ──
            // NEVER call SetDestinations after AddClaim or chain it on the
            // constructor argument — see class-level doc comment #2.
            static Claim AC(string type, string value, params string[] destinations)
            {
                var c = new Claim(type, value);
                c.SetDestinations(destinations);
                return c;
            }

            var primaryRole = user.RoleAssignments.FirstOrDefault();

            // Standard OIDC claims → access token + identity token
            identity.AddClaim(AC(Claims.Subject, user.Id.Value.ToString(),
                Destinations.AccessToken, Destinations.IdentityToken));
            identity.AddClaim(AC(Claims.Email, user.Email,
                Destinations.AccessToken, Destinations.IdentityToken));
            identity.AddClaim(AC(Claims.Name, user.FullName,
                Destinations.AccessToken, Destinations.IdentityToken));

            // IES custom claims → access token AND identity token.
            // The Web app decodes the id_token (a plain signed JWT) to read these.
            // Access token is opaque/encrypted by OpenIddict — JwtSecurityToken
            // cannot extract claims from it. Identity token is always a plain JWT.
            identity.AddClaim(AC("tenant_id", tenantGuid.ToString(),
                Destinations.AccessToken, Destinations.IdentityToken));
            identity.AddClaim(AC("tenant_slug", "demo",
                Destinations.AccessToken, Destinations.IdentityToken));

            // Note: bu_id is now derived from DataAccessPolicies, not UserRoleAssignment
            // For Phase 1, using first DataAccessPolicy's BusinessUnitId or default
            var buId = user.DataAccessPolicies.FirstOrDefault()?.DataAccessPolicyId.Value
                       ?? Guid.Parse("E6009CB1-CE39-4D91-9CF8-E0774825A442");
            identity.AddClaim(AC("bu_id", buId.ToString(),
                Destinations.AccessToken, Destinations.IdentityToken));

            // Role claims → both tokens so cookie principal has roles for [Authorize]
            foreach (var ra in user.RoleAssignments)
                identity.AddClaim(AC(Claims.Role, ra.RoleId.Value.ToString(),
                    Destinations.AccessToken, Destinations.IdentityToken));

            var principal = new ClaimsPrincipal(identity);
            principal.SetScopes(
                Scopes.OpenId,
                Scopes.Profile,
                Scopes.Email,
                Scopes.Roles);
            principal.SetResources("IESEnterprise");

            await context.SignInAsync(
                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, principal);
        });
    }

    // ── SHA-256 password verification ─────────────────────────────────────────
    // Must match AdminUserSeeder.HashPassword(). Phase 1 only.
    // Replace with ASP.NET Core PasswordHasher before production.
    private static bool VerifyPassword(string password, string storedHash)
    {
        var computed = Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(password)));
        return computed == storedHash;
    }

    // ── OIDC discovery document ───────────────────────────────────────────────
    private static async Task HandleDiscovery(HttpContext context)
    {
        var baseUrl =
            $"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}";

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
            grant_types_supported = new[] { "password", "authorization_code", "refresh_token" },
            subject_types_supported = new[] { "public" },
            id_token_signing_alg_values_supported = new[] { "RS256" },
            token_endpoint_auth_methods_supported = new[] { "client_secret_basic", "client_secret_post" },
        };

        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(discovery);
    }
}