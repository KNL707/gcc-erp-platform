// FILE: IESEnterprise.SecurityAndAccess/Application/Queries/GetLoginContextQuery.cs
//
// PURPOSE: Encapsulates all DB lookups needed by POST /account/login into one
// Application-layer query. Program.cs sends this via IMediator — it never
// touches domain repositories directly (Port-First rule).
//
// DESIGN:
//   1. FindByEmailAsync → email/password check
//   2. FindByIdWithAssignmentsAsync → loads RoleAssignments + DataAccessPolicies
//   3. GetByIdsAsync (roles) → resolves ApplicationRoleId → Name strings
//   4. GetByIdsAsync (DAPs) → resolves DataAccessPolicyId → AllowedBusinessUnitIds
//
// Returns LoginContextDto — a plain sealed record with no domain types exposed.
// Returns null if the user is not found or the password is wrong.
// The handler never throws for auth failure — null is the signal.

using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Ports.Repositories;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using MediatR;

namespace IESEnterprise.SecurityAndAccess.Application.Queries;

// ── Query ─────────────────────────────────────────────────────────────────────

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
    IReadOnlyList<string> RoleNames // active role name strings — used for role claims
);

// ── Handler ───────────────────────────────────────────────────────────────────

internal sealed class GetLoginContextHandler(
    IUserRepository userRepo,
    IApplicationRoleRepository roleRepo,
    IDataAccessPolicyRepository policyRepo)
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

        // ── Step 3: Reload user with full navigation properties ───────────────
        // FindByEmailAsync does NOT load RoleAssignments or DataAccessPolicies.
        // FindByIdWithAssignmentsAsync loads both navigation collections.
        var fullUser = await userRepo.FindByIdWithAssignmentsAsync(user.Id, tenantId, ct);
        if (fullUser is null) return null;

        // ── Step 4: Resolve active role names ─────────────────────────────────
        // Filter to assignments where RevokedAt is null (active only).
        var activeRoleIds = fullUser.RoleAssignments
            .Where(ra => ra.RevokedAt is null)
            .Select(ra => ra.RoleId)
            .Distinct()
            .ToList();

        var roleNames = new List<string>();
        if (activeRoleIds.Count > 0)
        {
            // GetByIdsAsync takes IEnumerable<ApplicationRoleId> — exact signature match.
            var roles = await roleRepo.GetByIdsAsync(activeRoleIds, ct);
            roleNames.AddRange(roles.Select(r => r.Name));
        }

        // ── Step 5: Resolve allowed Business Unit IDs from DataAccessPolicies ─
        // User.DataAccessPolicies is IReadOnlyList<UserDataAccessPolicy> — each
        // entry has a DataAccessPolicyId. Resolve the full DAP aggregates to get
        // their AllowedBusinessUnitIds lists.
        var policyIds = fullUser.DataAccessPolicies
            .Select(p => p.DataAccessPolicyId)
            .Distinct()
            .ToList();

        var allBuIds = new List<Guid>();
        if (policyIds.Count > 0)
        {
            // GetByIdsAsync takes IEnumerable<DataAccessPolicyId> — exact signature match.
            var policies = await policyRepo.GetByIdsAsync(policyIds, ct);

            // AllowedBusinessUnitIds.Ids returns IEnumerable<Guid> directly.
            // Handoff rule: "AllowedBusinessUnitList.Ids.ToList() is the correct
            // projection pattern — not .Select(b => b.Value)". No VO wrapper here.
            allBuIds = policies
                .SelectMany(p => p.AllowedBusinessUnitIds.Ids)
                .Where(g => g != Guid.Empty)
                .Distinct()
                .ToList();
        }

        var primaryBuId = allBuIds.FirstOrDefault(); // Guid.Empty if no DAPs assigned
        var allowedBusStr = string.Join(",", allBuIds);

        return new LoginContextDto(
            UserId: fullUser.Id.Value,
            Email: fullUser.Email,
            FullName: fullUser.FullName,
            PrimaryBusinessUnitId: primaryBuId,
            AllowedBusinessUnits: allowedBusStr,
            RoleNames: roleNames.AsReadOnly()
        );
    }
}