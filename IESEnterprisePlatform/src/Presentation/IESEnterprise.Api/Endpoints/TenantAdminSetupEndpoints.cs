using IESEnterprise.Api.Seed;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace IESEnterprise.Api.Endpoints;

/// <summary>
/// OpsPortal-facing "Create Initial Admin User" flow for a newly provisioned
/// tenant. Split into two calls deliberately - see TenantAdminSeeder.cs's
/// class-level comment for why role names are never guessed/hardcoded here.
///
/// Wire this up in Program.cs the same way the existing tenant endpoints are
/// mapped - add immediately after app.MapTenantEndpoints():
///     app.MapTenantEndpoints();
///     app.MapTenantAdminSetupEndpoints();   // <-- add this line
///     app.MapEnterpriseEndpoints();
///     ...
///
/// Uses AllowAnonymous per rule 5.23 (Phase 1 pattern - consistent with every
/// other endpoint group in this codebase). Bypasses ITenantContext entirely
/// on purpose, same as SeededSecurityDbContextFactory itself - there is no
/// resolved tenant session for a tenant that doesn't have an admin user yet;
/// that's the whole problem this endpoint exists to solve.
///
/// Password handling (Decision b, confirmed): the ops admin never types a
/// password. create-admin generates a cryptographically random one
/// server-side, returns it ONCE in the response body (never persisted or
/// logged in plaintext anywhere else), and always sets MustChangePassword on
/// the created User. The OpsPortal dialog is responsible for displaying it to
/// the operator exactly once and not retaining it after the dialog closes.
///
/// NOTE: MustChangePassword is stored correctly by this flow but is NOT YET
/// enforced at login - see the follow-up task list in the conversation this
/// was built from (requires GetLoginContextQuery.cs / LoginContextDto /
/// the POST /account/login/password handler, none of which were available
/// when this was written).
/// </summary>
public static class TenantAdminSetupEndpoints
{
    public static IEndpointRouteBuilder MapTenantAdminSetupEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/tenants/{tenantId:guid}/admin-setup")
            .WithTags("TenantAdminSetup")
            .AllowAnonymous();

        // -- Step 1: seed system roles, return the REAL resulting list --
        group.MapPost("/seed-roles", async (
            Guid tenantId,
            ITenantStore tenantStore,
            SeededSecurityDbContextFactory factory,
            ILogger<TenantAdminSetupEndpointsMarker> logger,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");

            var tenant = await tenantStore.FindByIdAsync(new TenantId(tenantId), ct);
            if (tenant is null)
                return Results.NotFound($"Tenant '{tenantId}' not found.");

            try
            {
                var roles = await TenantAdminSeeder.SeedSystemRolesAsync(
                    factory, new TenantId(tenantId), tenant.Slug, logger);

                return Results.Ok(roles.Select(r => new SeededRoleResponse(r.RoleId, r.Name)));
            }
            catch (Exception ex)
            {
                logger.LogError(ex,
                    "TenantAdminSetupEndpoints: seed-roles failed for tenant {TenantId}.", tenantId);
                return Results.Problem(
                    title: "Failed to seed system roles.",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        });

        // -- Step 2: create the admin user with the caller-chosen roles --
        // Password is generated here, server-side. Request no longer carries one.
        group.MapPost("/create-admin", async (
            Guid tenantId,
            [FromBody] CreateAdminRequest request,
            ITenantStore tenantStore,
            SeededSecurityDbContextFactory factory,
            // [FromServices] added explicitly — RequestDelegateFactory's automatic
            // service-inference (IServiceProviderIsService.IsService) was returning
            // false for this specific parameter despite the type being genuinely
            // registered in ProvisioningExtensions.cs and AddProvisioning() being
            // called before app.Build() in Program.cs — verified both directly,
            // root cause of the inference failure itself not confirmed. This
            // attribute removes the dependency on that inference working at all,
            // the same documented fix used whenever Minimal API service-parameter
            // inference is unreliable, regardless of the underlying reason.
            [FromServices] IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories.ITenantUserDirectoryRepository directoryRepository,
            ILogger<TenantAdminSetupEndpointsMarker> logger,
            CancellationToken ct) =>
        {
            if (tenantId == Guid.Empty)
                return Results.BadRequest("tenantId is required.");

            if (string.IsNullOrWhiteSpace(request.AdminEmail) || !request.AdminEmail.Contains('@'))
                return Results.BadRequest("A valid AdminEmail is required.");

            if (string.IsNullOrWhiteSpace(request.AdminFullName))
                return Results.BadRequest("AdminFullName is required.");

            if (request.RoleNames is null || request.RoleNames.Count == 0)
                return Results.BadRequest("At least one role must be selected.");

            var tenant = await tenantStore.FindByIdAsync(new TenantId(tenantId), ct);
            if (tenant is null)
                return Results.NotFound($"Tenant '{tenantId}' not found.");

            try
            {
                // Only generate/return a password when we're actually about to
                // create a new user. If the user already exists (idempotent
                // re-run), CreateAdminAsync won't touch their credential, so
                // returning a fake "here's the password" would be actively
                // wrong - the UI must show "already existed" instead.
                string? generatedPassword = null;

                var alreadyExists = await UserAlreadyExistsAsync(
                    factory, new TenantId(tenantId), tenant.Slug, request.AdminEmail.Trim(), ct);

                var passwordToUse = alreadyExists
                    ? string.Empty // unused - CreateAdminAsync won't touch the credential for an existing user
                    : GenerateTemporaryPassword();

                if (!alreadyExists)
                    generatedPassword = passwordToUse;

                var result = await TenantAdminSeeder.CreateAdminAsync(
                    factory,
                    directoryRepository,
                    new TenantId(tenantId),
                    tenant.Slug,
                    request.AdminEmail.Trim(),
                    passwordToUse,
                    request.AdminFullName.Trim(),
                    request.RoleNames,
                    logger,
                    mustChangePassword: true);

                return Results.Ok(new CreateAdminResponse(
                    result.UserAlreadyExisted,
                    result.AdminUserId,
                    generatedPassword,
                    result.RolesAssigned,
                    result.RolesNotFound,
                    result.PolicyAssigned));
            }
            catch (Exception ex)
            {
                logger.LogError(ex,
                    "TenantAdminSetupEndpoints: create-admin failed for tenant {TenantId}.", tenantId);
                return Results.Problem(
                    title: "Failed to create admin user.",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        });

        return app;
    }

    /// <summary>
    /// Cheap existence check so create-admin knows whether to generate/return
    /// a password. Opens its own short-lived context deliberately - simpler
    /// and safer than threading an "already existed" flag backwards out of
    /// TenantAdminSeeder before it's actually computed it.
    /// </summary>
    private static async Task<bool> UserAlreadyExistsAsync(
        SeededSecurityDbContextFactory factory,
        TenantId tenantId,
        string tenantSlug,
        string email,
        CancellationToken ct)
    {
        using var db = factory.CreateForTenant(tenantSlug, tenantId);
        var count = await db.Database
            .SqlQuery<int>($"""
                SELECT COUNT(*) AS [Value]
                FROM [security].[Users]
                WHERE [TenantId] = {tenantId.Value}
                  AND [Email]    = {email}
                """)
            .SingleAsync(ct);
        return count > 0;
    }

    /// <summary>
    /// Generates a random temporary password guaranteed to satisfy the same
    /// shape CreateUser.razor's client-side validator requires (>= 8 chars,
    /// at least 1 uppercase, at least 1 digit) - not because this path is
    /// validated by that code, but so the temporary password behaves
    /// consistently with every other password in the system if the admin
    /// ever needs to type it manually (e.g. into a support ticket).
    /// </summary>
    private static string GenerateTemporaryPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";      // no I/O - avoids visual ambiguity
        const string lower = "abcdefghijkmnopqrstuvwxyz";      // no l
        const string digits = "23456789";                       // no 0/1
        const string all = upper + lower + digits;

        Span<byte> buffer = stackalloc byte[12];
        RandomNumberGenerator.Fill(buffer);

        var chars = new char[12];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = all[buffer[i] % all.Length];

        // Guarantee at least one uppercase and one digit regardless of what
        // the random draw produced, without weakening overall randomness.
        chars[0] = upper[buffer[0] % upper.Length];
        chars[1] = digits[buffer[1] % digits.Length];

        return new string(chars);
    }
}

// Marker type purely so ILogger<T> has a stable category name distinct from
// the static TenantAdminSetupEndpoints class (ILogger<T> requires a
// non-static type parameter).
internal sealed class TenantAdminSetupEndpointsMarker;

// -- Top-level request/response records - never nested (rule 5.18 convention) --

public sealed record SeededRoleResponse(Guid RoleId, string Name);

public sealed record CreateAdminRequest(
    string AdminEmail,
    string AdminFullName,
    IReadOnlyList<string> RoleNames);

public sealed record CreateAdminResponse(
    bool UserAlreadyExisted,
    Guid AdminUserId,
    string? GeneratedPassword,
    IReadOnlyList<string> RolesAssigned,
    IReadOnlyList<string> RolesNotFound,
    bool PolicyAssigned);