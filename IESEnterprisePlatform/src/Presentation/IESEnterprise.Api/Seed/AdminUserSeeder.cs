using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.Api.Seed;

/// <summary>
/// Seeds the initial admin user for the demo tenant on first startup.
/// Called from Program.cs after app.Build().
///
/// Delegates entirely to TenantAdminSeeder (see TenantAdminSeeder.cs) - the
/// SOLE source of truth for this seeding logic. Do not reintroduce a parallel
/// EnsureAdminUserAsync/EnsureSystemRolesAsync implementation in this file -
/// a prior version of this file had its own drifted copy of that logic that
/// still used the .Include(u => u.RoleAssignments).Include(u => u.DataAccessPolicies)
/// LINQ pattern, which crashes with an IConvertible/Sanitize exception on
/// ApplicationRoles/DataAccessPolicies (see TenantAdminSeeder.cs's class-level
/// comment for the confirmed root cause). That drift is exactly why this file
/// was rewritten to delegate instead of maintain its own copy - one fixed
/// implementation, not two forks that silently diverge.
///
/// Preserves the exact original demo-tenant behavior, including the
/// swallow-and-log exception handling required because this runs at app
/// startup and must never crash the API.
///
/// Credentials (change immediately after first login):
///   Email:    admin@ies.local
///   Password: Admin@123456
///
/// NOTE: the role list below ("EnterpriseAdministrator", "Security Administrator")
/// predates the current MainLayout.IsAdmin check (which looks for
/// "Tenant / Platform Admin", "Security Administrator", "CRM System Administrator" -
/// see v9 Sprint 12). "Security Administrator" matches, so the demo admin's menu
/// access already works today, but "EnterpriseAdministrator" doesn't match any of
/// the three names MainLayout checks - it grants nothing there specifically.
/// Not fixed here (unrelated to this task's scope and this path is confirmed
/// working) - flagging for whoever next touches role-name consistency.
/// </summary>
public static class AdminUserSeeder
{
    // -- Demo tenant - must match DevTenantSeeder exactly --
    private static readonly TenantId DemoTenantId =
        new(Guid.Parse("43310732-92cd-4953-afb7-17c34e30838e"));

    private const string DemoTenantSlug = "demo";

    // -- Admin credentials --
    private const string AdminEmail = "admin@ies.local";
    private const string AdminPassword = "Admin@123456";
    private const string AdminFullName = "IES Administrator";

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
            var directoryRepository = sp.GetRequiredService<
                IESEnterprise.Platform.Provisioning.Domain.Ports.Repositories.ITenantUserDirectoryRepository>();

            await TenantAdminSeeder.SeedSystemRolesAsync(
                factory, DemoTenantId, DemoTenantSlug, logger);

            // mustChangePassword: false (default) - deliberately preserves the
            // original demo-tenant behavior. This is a fixed, well-known dev
            // credential documented in this file's own summary, not a
            // system-generated one-time password like the OpsPortal flow -
            // forcing a change here would break the documented "log in with
            // admin@ies.local / Admin@123456" convenience this tenant exists for.
            var result = await TenantAdminSeeder.CreateAdminAsync(
                factory,
                directoryRepository,
                DemoTenantId,
                DemoTenantSlug,
                AdminEmail,
                AdminPassword,
                AdminFullName,
                AdminRoleNames,
                logger);

            if (result.RolesNotFound.Count > 0)
            {
                logger.LogWarning(
                    "AdminUserSeeder: roles not found for demo tenant: {Roles}",
                    string.Join(", ", result.RolesNotFound));
            }
        }
        catch (Exception ex)
        {
            // Never crash the API on seeder failure - admin can be created via UI.
            logger.LogError(ex, "AdminUserSeeder: unexpected failure - continuing startup.");
        }
    }
}