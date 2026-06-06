using IESEnterprise.Platform.Multitenancy;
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
/// Uses SeededSecurityDbContextFactory to bypass ITenantContext — the normal
/// SecurityDbContext registration requires an active HTTP request with a resolved
/// tenant slug, which doesn't exist at startup.
///
/// Credentials (change immediately after first login):
///   Email:    admin@ies.local
///   Password: Admin@123456
/// </summary>
public static class AdminUserSeeder
{
    // ── Demo tenant — must match DevTenantSeeder ──────────────────────────────
    private static readonly TenantId DemoTenantId =
        new(Guid.Parse("43310732-92cd-4953-afb7-17c34e30838e"));

    private const string DemoTenantSlug = "demo";

    // ── Admin credentials ─────────────────────────────────────────────────────
    private const string AdminEmail = "admin@ies.local";   // single source of truth
    private const string AdminPassword = "Admin@123456";
    private const string AdminFullName = "IES Administrator";

    public static async Task SeedAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;

        try
        {
            // ── 1. Build DbContext directly — bypasses ITenantContext ─────────
            // SeededSecurityDbContextFactory uses ITenantConnectionResolver (Singleton,
            // available at startup) to get the connection string, then constructs
            // SecurityDbContext with a stub ITenantContext returning demo tenant values.
            var factory = sp.GetRequiredService<SeededSecurityDbContextFactory>();
            using var context = factory.CreateForTenant(DemoTenantSlug, DemoTenantId);

            // ── 2. Idempotency check — use AdminEmail constant ────────────────
            // Use AnyAsync + email projection — avoids SELECT on PK column which may
            // have a different column name (UserId vs Id) in the EF configuration.
            var alreadyExists = await context.Users
                .AsNoTracking()
                .Where(u => u.TenantId == DemoTenantId)
                .AnyAsync(u => u.Email == AdminEmail);

            if (alreadyExists)
            {
                logger.LogInformation("AdminUserSeeder: '{Email}' already exists — skipping.", AdminEmail);
                return;
            }

            // ── 3. Hash password (SHA256 — must match POST /account/login) ────
            var passwordHash = HashPassword(AdminPassword);
            var credential = HashedCredential.From(passwordHash);

            // ── 4. Create user aggregate using the AdminEmail constant ─────────
            var adminUser = User.Create(
                tenantId: DemoTenantId,
                email: AdminEmail,
                fullName: AdminFullName,
                passwordCredential: credential);

            // ── 5. Assign SecurityAdministrator role if it exists ─────────────
            // BusinessUnit is in EnterpriseStructure context (ADR-004) — cannot be
            // queried here. Use Guid.Empty as a platform-level BU scope sentinel.
            // Admin can reassign via UI once a real BU is provisioned.
            // Query only the RoleId — avoids SELECT on PK column name mismatch.
            // ApplicationRoleId is the strongly-typed VO; the Guid value is what we need.
            var securityAdminRoleId = await context.ApplicationRoles
                .AsNoTracking()
                .Where(r => r.Name == "SecurityAdministrator" && r.TenantId == DemoTenantId)
                .Select(r => (Guid?)r.Id.Value)
                .FirstOrDefaultAsync();

            if (securityAdminRoleId.HasValue)
            {
                var roleId = new IESEnterprise.SecurityAndAccess.Domain.ValueObjects.ApplicationRoleId(
                    securityAdminRoleId.Value);
                // User.AssignRole(ApplicationRoleId roleId, Guid businessUnitId)
                // Guid.Empty = platform-level scope (no BU yet at seed time)  Guid.Parse("E6009CB1-CE39-4D91-9CF8-E0774825A442")
                adminUser.AssignRole(roleId );
                logger.LogInformation("AdminUserSeeder: assigned SecurityAdministrator role.");
            }
            else
            {
                logger.LogWarning(
                    "AdminUserSeeder: SecurityAdministrator role not found. " +
                    "Seed roles first via ApplicationRoles screen, then assign via UI.");
            }

            // ── 6. Save directly via DbContext (NOT IUserRepository) ──────────
            // IUserRepository.AddAsync calls IOutboxDispatcher which needs IBus.
            // MassTransit may not have started yet. Direct EF save avoids outbox.
            await context.Users.AddAsync(adminUser);
            await context.SaveChangesAsync();
            adminUser.ClearDomainEvents();

            logger.LogInformation(
                "AdminUserSeeder: created admin user '{Email}' for tenant '{Slug}'.",
                AdminEmail, DemoTenantSlug);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "AdminUserSeeder: failed to seed admin user.");
            throw;
        }
    }

    private static string HashPassword(string password) =>
        Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(password)));
}
