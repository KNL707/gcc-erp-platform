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
///
///   1. SeededSecurityDbContextFactory bypasses ITenantContext.
///      /connect/token is excluded from TenantResolutionMiddleware. The normal
///      IUserRepository path requires an active HTTP request with a resolved tenant
///      slug. SeededSecurityDbContextFactory constructs SecurityDbContext with fixed
///      tenant values, bypassing the middleware entirely.
///
///   2. Role claims MUST emit the role NAME, not the role Guid.
///      ClaimsPrincipal.IsInRole("EnterpriseAdministrator") reads the claim value.
///      The previous implementation emitted RoleId.Value.ToString() (a Guid string)
///      which never matched any role-name check, making IsAdmin always false and
///      hiding all menu items. The fix: Include ApplicationRole navigation and emit
///      ra.Role.Name.
///
///   3. bu_id MUST come from DataAccessPolicy.AllowedBusinessUnitIds, not PolicyId.
///      The previous implementation used DataAccessPolicyId.Value (the policy's own
///      identity Guid) as bu_id. That is meaningless to MainLayout and every screen
///      that reads BusinessUnitId. The fix: read AllowedBusinessUnitIds from the
///      policy, emit the first one as bu_id, and emit all as "allowed_bus" for the
///      multi-BU selector (issue #44).
///
///   4. SetDestinations BEFORE AddClaim — never chain on the constructor argument.
///      OpenIddict reads Claim.Properties["oi_cl_destinations"] at SignInAsync time.
///      The AC() helper enforces: construct → set destinations → add to identity.
///
///   5. Three Include() calls are required: RoleAssignments, RoleAssignments.Role,
///      DataAccessPolicies. Without them EF lazy-loading is not configured and all
///      navigation collections are empty — producing anonymous JWTs with no roles.
/// </summary>
public static class OpenIddictEndpoints
{
    public static void MapOpenIddictEndpoints(this WebApplication app)
    {
        //app.MapGet("/.well-known/openid-configuration", HandleDiscovery)
        //    .WithName("DiscoveryEndpoint")
        //    .ExcludeFromDescription();

        // ── POST /connect/token — password grant ──────────────────────────────
        app.MapPost("/connect/token", async (HttpContext context, CancellationToken ct) =>
        {
            var request = context.GetOpenIddictServerRequest()
                ?? throw new InvalidOperationException("OpenIddict request not found.");

            if (request.IsAuthorizationCodeGrantType() || request.IsRefreshTokenGrantType())
            {
                var result = await context.AuthenticateAsync(
                    OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);

                if (!result.Succeeded || result.Principal is null)
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    await context.Response.WriteAsJsonAsync(new
                    {
                        error = "invalid_grant",
                        error_description = "The token is no longer valid."
                    }, cancellationToken: ct);
                    return;
                }

                await context.SignInAsync(
                    OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, result.Principal);
                return;
            }

            if (!request.IsPasswordGrantType())
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new
                {
                    error = "unsupported_grant_type",
                    error_description = "Supported grant types: password, authorization_code, refresh_token."
                }, cancellationToken: ct);
                return;
            }

            // ── Load user via SeededSecurityDbContextFactory ──────────────────
            // Do NOT use IUserRepository — see class-level doc comment #1.
            var factory = context.RequestServices.GetRequiredService<SeededSecurityDbContextFactory>();
            var tenantGuid = Guid.Parse("43310732-92cd-4953-afb7-17c34e30838e");
            var tenantIdVo = new TenantId(tenantGuid);

            using var db = factory.CreateForTenant("demo", tenantIdVo);

            var email = request.Username?.Trim().ToLowerInvariant() ?? string.Empty;

            // Three Include() calls — see class-level doc comment #5.
            // IgnoreQueryFilters() + AsNoTracking() are safe here; token endpoint
            // is read-only and bypasses the global tenant filter deliberately.
            var user = await db.Users
                .AsNoTracking()
                .IgnoreQueryFilters()
                .Include(u => u.RoleAssignments)
                    .ThenInclude(ra => ra.Role)        // ← needed for ra.Role.Name
                .Include(u => u.DataAccessPolicies)
                    .ThenInclude(udap => udap.Policy)  // ← needed for AllowedBusinessUnitIds
                .FirstOrDefaultAsync(u => u.Email == email, ct);

            if (user is null || !VerifyPassword(request.Password ?? string.Empty, user.PasswordCredential.Hash))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new
                {
                    error = "invalid_grant",
                    error_description = "Invalid credentials."
                }, cancellationToken: ct);
                return;
            }

            if (!user.IsActive)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new
                {
                    error = "account_disabled",
                    error_description = "User account is deactivated."
                }, cancellationToken: ct);
                return;
            }

            // ── Build claims identity ─────────────────────────────────────────
            var identity = new ClaimsIdentity(
                authenticationType: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
                nameType: Claims.Name,
                roleType: Claims.Role);

            // AC helper: construct claim with destinations BEFORE AddClaim.
            // Never chain SetDestinations on the constructor argument — see doc #4.
            static Claim AC(string type, string value, params string[] destinations)
            {
                var c = new Claim(type, value);
                c.SetDestinations(destinations);
                return c;
            }

            // ── Standard OIDC claims ──────────────────────────────────────────
            identity.AddClaim(AC(Claims.Subject, user.Id.Value.ToString(),
                Destinations.AccessToken, Destinations.IdentityToken));
            identity.AddClaim(AC(Claims.Email, user.Email,
                Destinations.AccessToken, Destinations.IdentityToken));
            identity.AddClaim(AC(Claims.Name, user.FullName,
                Destinations.AccessToken, Destinations.IdentityToken));

            // ── Tenant claims ─────────────────────────────────────────────────
            identity.AddClaim(AC("tenant_id", tenantGuid.ToString(),
                Destinations.AccessToken, Destinations.IdentityToken));
            identity.AddClaim(AC("tenant_slug", "demo",
                Destinations.AccessToken, Destinations.IdentityToken));

            // ── Business Unit claims (issue #44 fix) ──────────────────────────
            // Collect all BusinessUnitIds the user can access from their assigned
            // DataAccessPolicies. Empty AllowedBusinessUnitIds list means
            // unrestricted (the "All Access" seeded policy) — in that case we
            // cannot derive a specific BU id from the policy, so we emit a
            // well-known sentinel that MainLayout interprets as "all BUs".
            //
            // bu_id  → the primary BU for this session (first non-empty list entry,
            //          or Guid.Empty if the policy is unrestricted)
            // allowed_bus → comma-separated list of all allowed BU Guids, consumed
            //               by BlazorCurrentUserContext.InitialiseAsync() to populate
            //               AllowedBusinessUnitIds for the BU selector (issue #44)


            var allAllowedBuIds = user.DataAccessPolicies
                .Where(udap => udap.Policy != null && udap.Policy.AllowedBusinessUnitIds != null)
                .SelectMany(udap => udap.Policy!.AllowedBusinessUnitIds.Ids) // FIX: was .ToRaw() — a string,
                                                                             // which SelectMany iterated as
                                                                             // IEnumerable<char>, shredding
                                                                             // each GUID into single characters.
                .Select(id => id.ToString())
                .Distinct()
                .ToList(); // Evaluated immediately to prevent multiple execution paths

            // FIX: removed the per-BU `foreach (var buId in allAllowedBuIds) AddClaim(new Claim("bu_id", buId))`
            // loop that was here — it added one bu_id claim per BU with no destinations set (so OpenIddict
            // would drop them from the token anyway), duplicating and conflicting with the single primaryBuId
            // claim added below, which is the only bu_id claim that should exist.

            // Safe default check to prevent NullReferenceException
            var primaryBuId = allAllowedBuIds.FirstOrDefault() ?? Guid.Empty.ToString();

            identity.AddClaim(AC("bu_id", primaryBuId,
                Destinations.AccessToken, Destinations.IdentityToken));

            if (allAllowedBuIds.Count > 0)
            {
                identity.AddClaim(AC("allowed_bus",
                    string.Join(',', allAllowedBuIds), // Redundant .Select() removed
                    Destinations.AccessToken, Destinations.IdentityToken));
            }

            // ── Role claims — emit NAME, not Guid (doc comment #2) ───────────
            // Only active (non-revoked) assignments contribute to the token.
            // ClaimsPrincipal.IsInRole(string) matches against the claim VALUE,
            // so the value MUST be the human-readable role name
            // (e.g. "EnterpriseAdministrator"), not the ApplicationRoleId Guid.
            var activeRoleNames = user.RoleAssignments
                .Where(ra => ra.RevokedAt == null && ra.Role is not null)
                .Select(ra => ra.Role!.Name)
                .Distinct()
                .ToList();

            foreach (var roleName in activeRoleNames)
            {
                identity.AddClaim(AC(Claims.Role, roleName,
                    Destinations.AccessToken, Destinations.IdentityToken));
            }

            // ── Finalise principal ────────────────────────────────────────────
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

    // ── Password verification ─────────────────────────────────────────────────
    // SHA-256 — must match AdminUserSeeder.HashPassword(). Phase 1 only.
    // Replace with ASP.NET Core PasswordHasher before production.
    private static bool VerifyPassword(string password, string storedHash)
    {
        var computed = Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(password)));
        return computed == storedHash;
    }

    // ── OIDC discovery document ───────────────────────────────────────────────
    //private static async Task HandleDiscovery(HttpContext context)
    //{
    //    var baseUrl =
    //        $"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}";

    //    var discovery = new
    //    {
    //        issuer = baseUrl,
    //        authorization_endpoint = $"{baseUrl}/connect/authorize",
    //        token_endpoint = $"{baseUrl}/connect/token",
    //        userinfo_endpoint = $"{baseUrl}/connect/userinfo",
    //        end_session_endpoint = $"{baseUrl}/connect/logout",
    //        jwks_uri = $"{baseUrl}/.well-known/jwks",
    //        scopes_supported = new[] { "openid", "profile", "email", "roles", "offline_access" },
    //        response_types_supported = new[] { "code" },
    //        response_modes_supported = new[] { "query", "form_post" },
    //        grant_types_supported = new[] { "password", "authorization_code", "refresh_token" },
    //        subject_types_supported = new[] { "public" },
    //        id_token_signing_alg_values_supported = new[] { "RS256" },
    //        token_endpoint_auth_methods_supported = new[] { "client_secret_basic", "client_secret_post" },
    //    };

    //    context.Response.ContentType = "application/json";
    //    await context.Response.WriteAsJsonAsync(discovery);
    //}
}