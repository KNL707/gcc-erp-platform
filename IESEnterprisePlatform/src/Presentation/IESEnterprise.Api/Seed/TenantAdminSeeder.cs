using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Api.Seed;

/// <summary>
/// Generalized version of AdminUserSeeder's five-step logic, parameterized by
/// tenant instead of hardcoded to 'demo'. Used by:
///   - AdminUserSeeder (startup, hardcoded to the demo tenant — unchanged behavior)
///   - The OpsPortal "Create Initial Admin User" action (on-demand, any tenant)
///
/// Deliberately does NOT swallow exceptions the way AdminUserSeeder's startup
/// path does — an on-demand ops action must surface real errors to the caller,
/// not silently log-and-continue like a background seeder that must never
/// crash app startup.
///
/// Split into two entry points rather than one combined call:
///   1. SeedSystemRolesAsync — idempotent, returns the REAL resulting role
///      names/IDs so the UI can render an accurate checkbox list. Do not
///      hardcode a guessed role-name array anywhere that calls this — the
///      exact system role names (spacing, slashes) are load-bearing per
///      project convention (role names must never be normalized) and this
///      file has no visibility into SystemRoleSeeder's actual output shape
///      without querying it.
///   2. CreateAdminAsync — takes the caller's chosen role names explicitly,
///      does NOT invent a default list.
/// </summary>
public static class TenantAdminSeeder
{
    public sealed record SeededRole(Guid RoleId, string Name);

    public sealed record CreateAdminResult(
        bool UserAlreadyExisted,
        Guid AdminUserId,
        IReadOnlyList<string> RolesAssigned,
        IReadOnlyList<string> RolesNotFound,
        bool PolicyAssigned);

    /// <summary>
    /// Root-cause finding (post-#46): EF.Property&lt;Guid&gt;(x, "TenantId") does
    /// NOT bypass the column's configured value converter the way rule 5.22
    /// assumes — the comparand parameter still gets routed through the
    /// property's relational type mapping, which calls
    /// ValueConverter&lt;TenantId,Guid&gt;.Sanitize against a raw Guid and crashes
    /// (TenantId is not IConvertible). This has now been confirmed against
    /// THREE independent call sites, always on the same two entities:
    /// ApplicationRole and DataAccessPolicy — the only two entities in this
    /// DbContext that ALSO carry a second, class-typed converter (PermissionSet;
    /// AllowedBusinessUnitList/AllowedLegalEntityList) alongside their TenantId
    /// conversion. User/UserRoleAssignment/UserDataAccessPolicy, which only have
    /// simple Guid-backed VO converters, have not exhibited this crash.
    /// Standing rule for this file: NEVER use LINQ (EF.Property or otherwise)
    /// against db.ApplicationRoles or db.DataAccessPolicies. Raw SQL only.
    /// </summary>
    private sealed record RoleRow(Guid Id, string Name);

    // ─────────────────────────────────────────────────────────────────────────
    // Entry point 1 — seed system roles, return the real resulting list
    // ─────────────────────────────────────────────────────────────────────────
    public static async Task<IReadOnlyList<SeededRole>> SeedSystemRolesAsync(
        SeededSecurityDbContextFactory factory,
        TenantId tenantId,
        string tenantSlug,
        ILogger logger)
    {
        using var db = factory.CreateForTenant(tenantSlug, tenantId);

        // Raw SQL count — avoids VO LINQ translation issues (rule 5.22).
        var existingCount = await db.Database
            .SqlQuery<int>($"""
                SELECT COUNT(*) AS [Value]
                FROM [security].[ApplicationRoles]
                WHERE [TenantId] = {tenantId.Value}
                  AND [IsSystemRole] = 1
                """)
            .SingleAsync();

        if (existingCount < 10)
        {
            logger.LogInformation(
                "TenantAdminSeeder: tenant {TenantId} has {Count} system roles, expected 10 — seeding.",
                tenantId.Value, existingCount);

            var roles = SecurityAndAccess.Infrastructure.SystemRoleSeeder
                .CreateSystemRoles(tenantId.Value);

            var existingNames = await db.Database
                .SqlQuery<string>($"""
                    SELECT [Name] AS [Value]
                    FROM [security].[ApplicationRoles]
                    WHERE [TenantId] = {tenantId.Value}
                    """)
                .ToListAsync();

            foreach (var role in roles)
            {
                if (existingNames.Contains(role.Name)) continue;
                await db.ApplicationRoles.AddAsync(role);
            }

            await db.SaveChangesAsync();
        }
        else
        {
            logger.LogInformation(
                "TenantAdminSeeder: tenant {TenantId} already has {Count} system roles — skipping seed.",
                tenantId.Value, existingCount);
        }

        // Always return the REAL current state, not what we think we just wrote —
        // covers both the "already existed" and "just seeded" paths identically.
        var rows = await db.Database
            .SqlQuery<RoleRow>($"""
                SELECT [RoleId] AS [Id], [Name]
                FROM [security].[ApplicationRoles]
                WHERE [TenantId] = {tenantId.Value} AND [IsSystemRole] = 1
                ORDER BY [Name]
                """)
            .ToListAsync();

        return rows.Select(r => new SeededRole(r.Id, r.Name)).ToList();
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Entry point 2 — create the admin user, assign the CALLER-CHOSEN roles,
    // ensure a workspace directory entry exists. DataAccessPolicy assignment
    // is deliberately NOT this flow's job — deferred to a dedicated screen
    // after first login (see the note at that section below for why).
    // ─────────────────────────────────────────────────────────────────────────
    public static async Task<CreateAdminResult> CreateAdminAsync(
        SeededSecurityDbContextFactory factory,
        IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories.ITenantUserDirectoryRepository directoryRepository,
        TenantId tenantId,
        string tenantSlug,
        string adminEmail,
        string adminPassword,
        string adminFullName,
        IReadOnlyList<string> roleNames,
        ILogger logger,
        // NEW - defaults false so AdminUserSeeder's existing demo-tenant call
        // is completely unaffected. The OpsPortal "Create Initial Admin User"
        // endpoint passes true explicitly - a system-generated temporary
        // password always requires a forced change on first login.
        bool mustChangePassword = false)
    {
        using var db = factory.CreateForTenant(tenantSlug, tenantId);

        // ── Ensure user exists (idempotent) ──────────────────────────────────
        var existingCount = await db.Database
            .SqlQuery<int>($"""
                SELECT COUNT(*) AS [Value]
                FROM [security].[Users]
                WHERE [TenantId] = {tenantId.Value}
                  AND [Email]    = {adminEmail}
                """)
            .SingleAsync();

        User adminUser;
        bool userAlreadyExisted = existingCount > 0;

        if (userAlreadyExisted)
        {
            logger.LogInformation(
                "TenantAdminSeeder: '{Email}' already exists for tenant {TenantId} — reusing.",
                adminEmail, tenantId.Value);

            adminUser = await LoadTrackedAdminUserAsync(db, tenantId, adminEmail);
        }
        else
        {
            var hash = HashPassword(adminPassword);
            var credential = HashedCredential.From(hash);
            adminUser = User.Create(tenantId, adminEmail, adminFullName, credential, mustChangePassword);

            await db.Users.AddAsync(adminUser);
            await db.SaveChangesAsync();
            adminUser.ClearDomainEvents();

            logger.LogInformation(
                "TenantAdminSeeder: created admin user '{Email}' (Id: {Id}) for tenant {TenantId}.",
                adminEmail, adminUser.Id.Value, tenantId.Value);

            // Reload with tracking + navigations for the steps below
            adminUser = await LoadTrackedAdminUserAsync(db, tenantId, adminEmail);
        }

        // ── Assign the caller-chosen roles ───────────────────────────────────
        var allRoleRows = await db.Database
            .SqlQuery<RoleRow>($"""
                SELECT [RoleId] AS [Id], [Name]
                FROM [security].[ApplicationRoles]
                WHERE [TenantId] = {tenantId.Value}
                """)
            .ToListAsync();

        var roleMap = allRoleRows
            .Where(r => roleNames.Contains(r.Name))
            .ToDictionary(r => r.Name, r => new ApplicationRoleId(r.Id));

        var assigned = new List<string>();
        var notFound = new List<string>();
        bool anyRoleAdded = false;

        foreach (var roleName in roleNames)
        {
            if (!roleMap.TryGetValue(roleName, out var roleId))
            {
                notFound.Add(roleName);
                logger.LogWarning(
                    "TenantAdminSeeder: role '{Name}' not found for tenant {TenantId} — skipping.",
                    roleName, tenantId.Value);
                continue;
            }

            var alreadyAssigned = adminUser.RoleAssignments
                .Any(ra => ra.RoleId == roleId && ra.RevokedAt == null);

            if (alreadyAssigned)
            {
                assigned.Add(roleName);
                continue;
            }

            adminUser.AssignRole(roleId);
            assigned.Add(roleName);
            anyRoleAdded = true;
        }

        if (anyRoleAdded)
        {
            await db.SaveChangesAsync();
            adminUser.ClearDomainEvents();
        }

        // ── DataAccessPolicy assignment — DEFERRED (not this flow's job) ──────
        // Per explicit decision: DataAccessPolicy is not needed for first login
        // and is created/assigned later via a dedicated Data Access Policy
        // screen — not as part of initial admin provisioning. This also
        // sidesteps Pool's schema drift on security.DataAccessPolicies (an
        // unexplained extra BusinessUnitId column causing an INSERT-time type
        // clash — still unresolved, but no longer blocking this flow) without
        // needing to fix that first. A user with no DataAccessPolicy yet
        // correctly falls back to bu_id = Guid.Empty / no allowed_bus claim
        // at login (see OpenIddictEndpoints.cs's existing empty-list handling)
        // — that's expected, not an error, for a brand-new admin pre-setup.
        bool policyAssigned = false;

        // ── Ensure workspace directory entry ──────────────────────────────────
        // TenantAdminSeeder operates entirely outside the normal
        // CreateUserHandler → domain event → outbox → UserCreatedDirectoryConsumer
        // pipeline (that's the whole reason SeededSecurityDbContextFactory exists —
        // no tenant context, no request pipeline). That means /account/login's
        // FindWorkspacesForEmailQuery — which reads ONLY from this directory, never
        // from security.Users directly — never learns about admins created this
        // way, even though the User row itself is created correctly. Confirmed
        // live: "Invalid email or password" on first login attempt for an admin
        // this endpoint had just created successfully moments earlier.
        //
        // Direct write here, guarded by ExistsAsync (the interface's own stated
        // idempotency guard, "outbox redelivery is expected, not exceptional" —
        // reused here for the same reason: safe to call whether or not the User
        // row itself needed creating this run). This does technically bypass the
        // "created/updated exclusively by UserCreatedDirectoryConsumer" comment on
        // TenantUserDirectoryEntry — routing this through a real domain event +
        // outbox dispatch would require giving this hand-built-context seeder
        // publishing capability it deliberately doesn't have, which is a much
        // larger change than this gap warrants.
        var directoryEntryExists = await directoryRepository.ExistsAsync(adminEmail, tenantId.Value);
        if (!directoryEntryExists)
        {
            var directoryEntry = IESEnterprise.Platform.Provisioning.Domain.Aggregates.TenantUserDirectoryEntry
                .Create(adminEmail, tenantId.Value, tenantSlug);
            await directoryRepository.AddAsync(directoryEntry);

            logger.LogInformation(
                "TenantAdminSeeder: added workspace directory entry for '{Email}' -> tenant {TenantId}.",
                adminEmail, tenantId.Value);
        }

        return new CreateAdminResult(
            UserAlreadyExisted: userAlreadyExisted,
            AdminUserId: adminUser.Id.Value,
            RolesAssigned: assigned,
            RolesNotFound: notFound,
            PolicyAssigned: policyAssigned);
    }

    /// <summary>
    /// Loads a tracked User with RoleAssignments/DataAccessPolicies populated.
    /// Confirmed by direct evidence (not theory): EF.Property&lt;Guid&gt;(...) ==
    /// value predicate translation against this DbContext is unreliable — it
    /// has now crashed on ApplicationRoles, DataAccessPolicies, AND Users (this
    /// exact query, in this exact method, on a live run). Raw SQL has never
    /// failed once, on any entity, all session. So: raw SQL to resolve the ID
    /// (no predicate translation at all), then FindAsync — a primary-key
    /// lookup, not an expression-tree predicate — to get a tracked entity.
    /// </summary>
    private static async Task<User> LoadTrackedAdminUserAsync(
        SecurityDbContext db, TenantId tenantId, string adminEmail)
    {
        var userIdRaw = await db.Database
            .SqlQuery<Guid>($"""
                SELECT [UserId] AS [Value]
                FROM [security].[Users]
                WHERE [TenantId] = {tenantId.Value} AND [Email] = {adminEmail}
                """)
            .SingleAsync();

        var adminUser = await db.Users.FindAsync(new UserId(userIdRaw))
            ?? throw new InvalidOperationException(
                $"User {userIdRaw} vanished between raw-SQL lookup and FindAsync — should be impossible within one method call.");

        await db.Entry(adminUser).Collection(u => u.RoleAssignments).LoadAsync();
        await db.Entry(adminUser).Collection(u => u.DataAccessPolicies).LoadAsync();

        return adminUser;
    }

    /// <summary>
    /// SHA-256 hash — must match VerifyPassword() in OpenIddictEndpoints.cs.
    /// Phase 1 only — replace with ASP.NET Core PasswordHasher before production.
    /// </summary>
    private static string HashPassword(string password) =>
        Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(password)));
}