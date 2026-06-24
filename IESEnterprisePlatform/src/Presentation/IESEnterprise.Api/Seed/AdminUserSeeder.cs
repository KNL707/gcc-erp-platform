using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Api.Seed;

/// <summary>
/// Seeds the initial admin user for the demo tenant on first startup.
/// Called from Program.cs after app.Build().
///
/// Seeding sequence (all idempotent):
///   1. Ensure system roles exist (SystemRoleSeeder)
///   2. Ensure admin user exists
///   3. Assign EnterpriseAdministrator + SecurityAdministrator roles to admin user
///   4. Ensure a default DataAccessPolicy exists
///   5. Assign that policy to the admin user
///
/// Uses SeededSecurityDbContextFactory to bypass ITenantContext — the normal
/// SecurityDbContext registration requires an active HTTP request with a resolved
/// tenant slug, which does not exist at startup.
///
/// Credentials (change immediately after first login):
///   Email:    admin@ies.local
///   Password: Admin@123456
/// </summary>
public static class AdminUserSeeder
{
    // ── Demo tenant — must match DevTenantSeeder exactly ─────────────────────
    private static readonly TenantId DemoTenantId =
        new(Guid.Parse("43310732-92cd-4953-afb7-17c34e30838e"));

    private const string DemoTenantSlug = "demo";

    // ── Admin credentials ─────────────────────────────────────────────────────
    private const string AdminEmail = "admin@ies.local";
    private const string AdminPassword = "Admin@123456";
    private const string AdminFullName = "IES Administrator";

    // ── Roles the admin user must hold ───────────────────────────────────────
    // EnterpriseAdministrator → drives IsAdmin in MainLayout → shows all menu items
    // SecurityAdministrator   → additional security module access
    private static readonly string[] AdminRoleNames =
    [
        "EnterpriseAdministrator",
        "Security Administrator"
    ];

    public static async Task SeedAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;

        try
        {
            var factory = sp.GetRequiredService<SeededSecurityDbContextFactory>();
            using var db = factory.CreateForTenant(DemoTenantSlug, DemoTenantId);

            // ── Step 1: Ensure system roles exist ────────────────────────────
            await EnsureSystemRolesAsync(db, logger);

            // ── Step 2: Ensure admin user exists ─────────────────────────────
            var adminUser = await EnsureAdminUserAsync(db, logger);
            if (adminUser is null) return; // fatal — logged inside

            // ── Step 3: Assign admin roles ────────────────────────────────────
            await EnsureRoleAssignmentsAsync(db, adminUser, logger);

            // ── Step 4: Ensure default DataAccessPolicy exists ────────────────
            var policy = await EnsureDefaultPolicyAsync(db, logger);

            // ── Step 5: Assign policy to admin user ───────────────────────────
            if (policy is not null)
                await EnsurePolicyAssignmentAsync(db, adminUser, policy, logger);
        }
        catch (Exception ex)
        {
            // Never crash the API on seeder failure — admin can be created via UI.
            logger.LogError(ex, "AdminUserSeeder: unexpected failure — continuing startup.");
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Step 1 — System roles
    // ─────────────────────────────────────────────────────────────────────────
    private static async Task EnsureSystemRolesAsync(
        SecurityDbContext db, ILogger logger)
    {
        // Raw SQL count to avoid VO LINQ translation issues (rule 5.22)
        var existingCount = await db.Database
            .SqlQuery<int>($"""
                SELECT COUNT(*) AS [Value]
                FROM [security].[ApplicationRoles]
                WHERE [TenantId] = {DemoTenantId.Value}
                  AND [IsSystemRole] = 1
                """)
            .SingleAsync();

        if (existingCount >= 10)
        {
            logger.LogInformation(
                "AdminUserSeeder: {Count} system roles already exist — skipping role seed.",
                existingCount);
            return;
        }

        logger.LogInformation(
            "AdminUserSeeder: found {Count} system roles, expected 10 — reseeding.",
            existingCount);

        var roles = SecurityAndAccess.Infrastructure.SystemRoleSeeder
            .CreateSystemRoles(DemoTenantId.Value);

        // Only insert roles that do not already exist by name
        var existingNames = await db.ApplicationRoles
            .IgnoreQueryFilters()
            .Where(r => EF.Property<Guid>(r, "TenantId") == DemoTenantId.Value)
            .Select(r => r.Name)
            .ToListAsync();

        foreach (var role in roles)
        {
            if (existingNames.Contains(role.Name)) continue;
            await db.ApplicationRoles.AddAsync(role);
            logger.LogInformation("AdminUserSeeder: inserting role '{Name}'.", role.Name);
        }

        await db.SaveChangesAsync();
        logger.LogInformation("AdminUserSeeder: system roles seeded.");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Step 2 — Admin user
    // ─────────────────────────────────────────────────────────────────────────
    private static async Task<User?> EnsureAdminUserAsync(
        SecurityDbContext db, ILogger logger)
    {
        // Raw SQL idempotency check — avoids VO LINQ translation (rule 5.22)
        var existingCount = await db.Database
            .SqlQuery<int>($"""
                SELECT COUNT(*) AS [Value]
                FROM [security].[Users]
                WHERE [TenantId] = {DemoTenantId.Value}
                  AND [Email]    = {AdminEmail}
                """)
            .SingleAsync();

        if (existingCount > 0)
        {
            logger.LogInformation(
                "AdminUserSeeder: '{Email}' already exists — loading.", AdminEmail);

            // Load the existing user with all navigations for subsequent steps
            return await db.Users
                .AsNoTracking()
                .IgnoreQueryFilters()
                .Include(u => u.RoleAssignments)
                .Include(u => u.DataAccessPolicies)
                .FirstOrDefaultAsync(u =>
                    EF.Property<Guid>(u, "TenantId") == DemoTenantId.Value &&
                    u.Email == AdminEmail);
        }

        var hash = HashPassword(AdminPassword);
        var credential = HashedCredential.From(hash);
        var adminUser = User.Create(DemoTenantId, AdminEmail, AdminFullName, credential);

        // Direct EF save — NOT via IUserRepository which triggers outbox
        // (MassTransit may not have started yet at seeder time)
        await db.Users.AddAsync(adminUser);
        await db.SaveChangesAsync();
        adminUser.ClearDomainEvents();

        logger.LogInformation(
            "AdminUserSeeder: created admin user '{Email}' (Id: {Id}).",
            AdminEmail, adminUser.Id.Value);

        return adminUser;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Step 3 — Role assignments
    // ─────────────────────────────────────────────────────────────────────────
    private static async Task EnsureRoleAssignmentsAsync(
        SecurityDbContext db, User adminUser, ILogger logger)
    {
        // Reload user with tracking + RoleAssignments so AssignRole mutates correctly
        var trackedUser = await db.Users
            .IgnoreQueryFilters()
            .Include(u => u.RoleAssignments)
            .FirstOrDefaultAsync(u =>
                EF.Property<Guid>(u, "TenantId") == DemoTenantId.Value &&
                u.Email == AdminEmail);

        if (trackedUser is null)
        {
            logger.LogWarning(
                "AdminUserSeeder: could not reload admin user for role assignment.");
            return;
        }

        // Load role IDs by name — one query, all needed roles
        var roleMap = await db.ApplicationRoles
            .IgnoreQueryFilters()
            .Where(r => EF.Property<Guid>(r, "TenantId") == DemoTenantId.Value
                     && AdminRoleNames.Contains(r.Name))
            .ToDictionaryAsync(r => r.Name, r => r.Id);

        bool anyAdded = false;

        foreach (var roleName in AdminRoleNames)
        {
            if (!roleMap.TryGetValue(roleName, out var roleId))
            {
                logger.LogWarning(
                    "AdminUserSeeder: role '{Name}' not found — skipping assignment.",
                    roleName);
                continue;
            }

            // Check active assignment already exists (soft-delete aware)
            var alreadyAssigned = trackedUser.RoleAssignments
                .Any(ra => ra.RoleId == roleId && ra.RevokedAt == null);

            if (alreadyAssigned)
            {
                logger.LogInformation(
                    "AdminUserSeeder: role '{Name}' already assigned — skipping.",
                    roleName);
                continue;
            }

            // Domain method — User.AssignRole(ApplicationRoleId) — global roles,
            // no BusinessUnitId needed (Sprint 11 architecture change, ADR-007 revised)
            trackedUser.AssignRole(roleId);
            anyAdded = true;

            logger.LogInformation(
                "AdminUserSeeder: assigned role '{Name}' to admin user.", roleName);
        }

        if (anyAdded)
        {
            await db.SaveChangesAsync();
            trackedUser.ClearDomainEvents();
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Step 4 — Default DataAccessPolicy
    // ─────────────────────────────────────────────────────────────────────────
    private static async Task<DataAccessPolicy?> EnsureDefaultPolicyAsync(
        SecurityDbContext db, ILogger logger)
    {
        var existingPolicy = await db.DataAccessPolicies
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p =>
                EF.Property<Guid>(p, "TenantId") == DemoTenantId.Value);

        if (existingPolicy is not null)
        {
            logger.LogInformation(
                "AdminUserSeeder: DataAccessPolicy '{Name}' already exists — skipping.",
                existingPolicy.Name);
            return existingPolicy;
        }

        // Empty BU/LE lists = unrestricted access (Phase 1 — all data visible)
        var policy = DataAccessPolicy.Create(
            tenantId: DemoTenantId,
            name: "All Access",
            contextName: "Platform",
            allowedBusinessUnitIds: [],
            allowedLegalEntityIds: [],
            description: "Unrestricted access policy for initial admin setup.");

        await db.DataAccessPolicies.AddAsync(policy);
        await db.SaveChangesAsync();
        policy.ClearDomainEvents();

        logger.LogInformation(
            "AdminUserSeeder: seeded 'All Access' DataAccessPolicy (Id: {Id}).",
            policy.Id.Value);

        return policy;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Step 5 — Policy assignment
    // ─────────────────────────────────────────────────────────────────────────
    private static async Task EnsurePolicyAssignmentAsync(
        SecurityDbContext db, User adminUser, DataAccessPolicy policy, ILogger logger)
    {
        // Reload with tracking + DataAccessPolicies
        var trackedUser = await db.Users
            .IgnoreQueryFilters()
            .Include(u => u.DataAccessPolicies)
            .FirstOrDefaultAsync(u =>
                EF.Property<Guid>(u, "TenantId") == DemoTenantId.Value &&
                u.Email == AdminEmail);

        if (trackedUser is null) return;

        var alreadyAssigned = trackedUser.DataAccessPolicies
            .Any(p => p.DataAccessPolicyId == policy.Id);

        if (alreadyAssigned)
        {
            logger.LogInformation(
                "AdminUserSeeder: DataAccessPolicy already assigned to admin — skipping.");
            return;
        }

        trackedUser.AssignDataAccessPolicy(policy.Id);
        await db.SaveChangesAsync();
        trackedUser.ClearDomainEvents();

        logger.LogInformation(
            "AdminUserSeeder: assigned DataAccessPolicy '{Name}' to admin user.",
            policy.Name);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Helpers
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// SHA-256 hash — must match VerifyPassword() in OpenIddictEndpoints.cs.
    /// Phase 1 only — replace with ASP.NET Core PasswordHasher before production.
    /// </summary>
    private static string HashPassword(string password) =>
        Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(password)));
}