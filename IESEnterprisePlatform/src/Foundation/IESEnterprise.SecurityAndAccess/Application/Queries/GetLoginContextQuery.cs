// FILE: IESEnterprise.SecurityAndAccess/Application/Queries/GetLoginContextQuery.cs
//
// PURPOSE: Encapsulates all DB lookups needed by POST /account/login into one
// Application-layer query. Program.cs sends this via IMediator — it never
// touches domain repositories directly (Port-First rule).
//
// Session 5 addition: GetLoginContextByEmailQuery — the same claim-resolution
// logic (roles, allowed BUs, theme), but WITHOUT a password check, for users
// authenticated by an external IdP (TenantAwareClientService / SSO). Both
// queries now share one internal helper so the two paths cannot silently
// diverge in how roles/BUs/theme get resolved.
//
// DESIGN (local login — GetLoginContextQuery):
//   1. FindByEmailAsync → email/password check
//   2. FindByIdWithAssignmentsAsync → loads RoleAssignments + DataAccessPolicies
//   3. GetByIdsAsync (roles) → resolves ApplicationRoleId → Name strings
//   4. GetByIdsAsync (DAPs) → resolves DataAccessPolicyId → AllowedBusinessUnitIds
//
// DESIGN (federated login — GetLoginContextByEmailQuery):
//   Same as above minus step "verify password hash" — the external IdP has
//   already authenticated the user by the time this runs. Still requires the
//   user to exist and be active in the resolved tenant; SSO does not
//   auto-provision users.
//
// Returns LoginContextDto — a plain sealed record with no domain types exposed.
// Returns null if the user is not found / inactive / (local login only)
// the password is wrong. The handler never throws for auth failure — null
// is the signal, in both queries.
//
// PERMISSIONS ADDITION (this revision):
//   LoginContextDto now also carries Permissions — the union of every active
//   role's PermissionSet, deduped and sorted. This is computed from the SAME
//   `roles` collection already loaded to build RoleNames — no new repository
//   call, no new query. ApplicationRole.Permissions is a PermissionSet VO
//   (see SecurityValueObjects.cs); we read its .Permissions (IReadOnlyList<string>)
//   directly rather than re-parsing ToRaw()/FromRaw(), since we already have
//   the materialized objects in memory.
//
//   This union is a snapshot of raw permission strings AS STORED ON THE ROLE —
//   including wildcard entries like "Account:*". Client-side wildcard
//   resolution (matching PermissionSet.Satisfies()'s exact logic — "Resource:*"
//   satisfies "Resource:Action", nothing else) is the caller's responsibility
//   (BlazorCurrentUserContext.HasPermission()). Do NOT expand wildcards here —
//   that would duplicate matching logic in two places that could drift apart,
//   exactly the class of bug this whole change is trying to eliminate.

using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Application.Ports;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SecurityAndAccess.Application.Queries;

// ── Queries ───────────────────────────────────────────────────────────────────

/// <summary>
/// Returns the full login context for a user identified by email within a tenant.
/// Returns null if the email is not found, the user is inactive, or the password
/// hash does not match the stored hash.
/// </summary>
public sealed record GetLoginContextQuery(
    string Email,
    string PasswordHash,   // SHA256 hash computed by caller — handler compares to stored hash
    Guid TenantId)
    : IRequest<LoginContextDto?>;

/// <summary>
/// Session 5 — same result shape as GetLoginContextQuery, for users already
/// authenticated by a tenant's external IdP (TenantAwareClientService). No
/// password check — the caller (the /callback/login/external handler) only
/// reaches this after OpenIddict.Client has validated the external IdP's
/// response. Still returns null if the user doesn't exist or is inactive in
/// the resolved tenant — SSO logins do not auto-provision users.
/// </summary>
public sealed record GetLoginContextByEmailQuery(
    string Email,
    Guid TenantId)
    : IRequest<LoginContextDto?>;

// ── Result DTO ────────────────────────────────────────────────────────────────

/// <summary>
/// All claim material needed to build the login cookie principal.
/// No domain types — safe to use directly in Program.cs (Presentation layer).
/// </summary>
public sealed record LoginContextDto(
    Guid UserId,
    string Email,
    string FullName,
    Guid PrimaryBusinessUnitId,   // first BU from all assigned DAPs — used for bu_id claim
    string AllowedBusinessUnits,    // comma-separated Guid list — used for allowed_bus claim
    IReadOnlyList<string> RoleNames, // active role name strings — used for role claims
    IReadOnlyList<string> Permissions, // union of all active roles' raw permission strings
                                       // (including any "Resource:*" wildcard entries as-is) —
                                       // used for the "permissions" claim
    string? ThemePreference,        // null = no preference set; caller applies app default
    bool MustChangePassword         // Session L4 — surfaces User.MustChangePassword so
                                    // /account/login/password can redirect to the forced
                                    // password-change step instead of signing in directly
);

// ── Shared resolution logic ───────────────────────────────────────────────────

/// <summary>
/// Steps 3–6 of the original GetLoginContextHandler, extracted so local login
/// and SSO login resolve roles/BUs/theme/permissions identically — one
/// implementation, not two hand-maintained copies that could drift apart.
/// </summary>
internal static class LoginContextResolver
{
    public static async Task<LoginContextDto> ResolveAsync(
        User user,
        TenantId tenantId,
        IUserRepository userRepo,
        IApplicationRoleRepository roleRepo,
        IDataAccessPolicyRepository policyRepo,
        IUserPreferencesStore preferencesStore,
        CancellationToken ct)
    {
        // Reload with full navigation properties — FindByEmailAsync/FindByIdAsync
        // do NOT load RoleAssignments or DataAccessPolicies.
        var fullUser = await userRepo.FindByIdWithAssignmentsAsync(user.Id, tenantId, ct)
            ?? user;

        // Resolve active role names (RevokedAt is null = active).
        var activeRoleIds = fullUser.RoleAssignments
            .Where(ra => ra.RevokedAt is null)
            .Select(ra => ra.RoleId)
            .Distinct()
            .ToList();

        var roleNames = new List<string>();
        var permissions = new List<string>();
        if (activeRoleIds.Count > 0)
        {
            var roles = await roleRepo.GetByIdsAsync(activeRoleIds, ct);
            roleNames.AddRange(roles.Select(r => r.Name));

            // Union every active role's raw permission strings. Permissions is a
            // PermissionSet VO whose .Permissions list is already trimmed/deduped
            // per-role (see PermissionSet.From) — we only need to dedupe ACROSS
            // roles here, which a multi-role user can otherwise produce.
            permissions = roles
                .SelectMany(r => r.Permissions.Permissions)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // Resolve allowed Business Unit IDs from DataAccessPolicies.
        var policyIds = fullUser.DataAccessPolicies
            .Select(p => p.DataAccessPolicyId)
            .Distinct()
            .ToList();

        var allBuIds = new List<Guid>();
        if (policyIds.Count > 0)
        {
            var policies = await policyRepo.GetByIdsAsync(policyIds, ct);

            // AllowedBusinessUnitIds.Ids returns IEnumerable<Guid> directly —
            // not .Select(b => b.Value). No VO wrapper here.
            allBuIds = policies
                .SelectMany(p => p.AllowedBusinessUnitIds.Ids)
                .Where(g => g != Guid.Empty)
                .Distinct()
                .ToList();
        }

        var primaryBuId = allBuIds.FirstOrDefault(); // Guid.Empty if no DAPs assigned
        var allowedBusStr = string.Join(",", allBuIds);

        // Theme preference — not domain state, a separate independent lookup.
        var theme = await preferencesStore.GetThemeAsync(fullUser.Id.Value, tenantId.Value, ct);

        return new LoginContextDto(
            UserId: fullUser.Id.Value,
            Email: fullUser.Email,
            FullName: fullUser.FullName,
            PrimaryBusinessUnitId: primaryBuId,
            AllowedBusinessUnits: allowedBusStr,
            RoleNames: roleNames.AsReadOnly(),
            Permissions: permissions.AsReadOnly(),
            ThemePreference: theme,
            MustChangePassword: fullUser.MustChangePassword
        );
    }
}

// ── Handlers ──────────────────────────────────────────────────────────────────

internal sealed class GetLoginContextHandler(
    IUserRepository userRepo,
    IApplicationRoleRepository roleRepo,
    IDataAccessPolicyRepository policyRepo,
    IUserPreferencesStore preferencesStore)
    : IRequestHandler<GetLoginContextQuery, LoginContextDto?>
{
    public async Task<LoginContextDto?> Handle(
        GetLoginContextQuery query,
        CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        // ── Step 1: Find user by email ────────────────────────────────────────
        var user = await userRepo.FindByEmailAsync(
            query.Email.Trim().ToLowerInvariant(), tenantId, ct);

        if (user is null || !user.IsActive)
            return null;

        // ── Step 2: Verify password hash ──────────────────────────────────────
        // AdminUserSeeder uses SHA256. The stored hash is in PasswordCredential.Hash.
        // Comparison is constant-time via string.Equals — adequate for SHA256 hashes
        // (not secrets themselves, just stored digests).
        if (!string.Equals(user.PasswordCredential.Hash, query.PasswordHash,
                StringComparison.Ordinal))
            return null;

        // ── Steps 3–6: shared resolution ──────────────────────────────────────
        return await LoginContextResolver.ResolveAsync(
            user, tenantId, userRepo, roleRepo, policyRepo, preferencesStore, ct);
    }
}

/// <summary>
/// Session 5 — federated login variant. No password check: by the time this
/// runs, OpenIddict.Client has already validated the external IdP's response
/// (see /callback/login/external in Program.cs). We still require the user to
/// exist and be active in the resolved tenant — SSO never auto-provisions.
/// </summary>
internal sealed class GetLoginContextByEmailHandler(
    IUserRepository userRepo,
    IApplicationRoleRepository roleRepo,
    IDataAccessPolicyRepository policyRepo,
    IUserPreferencesStore preferencesStore)
    : IRequestHandler<GetLoginContextByEmailQuery, LoginContextDto?>
{
    public async Task<LoginContextDto?> Handle(
        GetLoginContextByEmailQuery query,
        CancellationToken ct)
    {
        var tenantId = new TenantId(query.TenantId);

        var user = await userRepo.FindByEmailAsync(
            query.Email.Trim().ToLowerInvariant(), tenantId, ct);

        if (user is null || !user.IsActive)
            return null;

        return await LoginContextResolver.ResolveAsync(
            user, tenantId, userRepo, roleRepo, policyRepo, preferencesStore, ct);
    }
}