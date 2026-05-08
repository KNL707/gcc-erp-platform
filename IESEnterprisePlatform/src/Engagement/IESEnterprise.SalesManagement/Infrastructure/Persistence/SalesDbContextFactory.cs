using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence;

public sealed class SalesDbContextFactory : IDesignTimeDbContextFactory<SalesDbContext>
{
    public SalesDbContext CreateDbContext(string[] args)
    {
        var apiPath = Path.Combine(Directory.GetCurrentDirectory(),
            "..", "..", "Presentation", "IESEnterprise.Api");
        var config = new ConfigurationBuilder()
            .SetBasePath(Path.GetFullPath(apiPath))
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();
        var connString = config.GetConnectionString("Platform")
            ?? "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=;TrustServerCertificate=True;";

        var opts = new DbContextOptionsBuilder<SalesDbContext>();
        opts.UseSqlServer(connString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", "sales"));

        return new SalesDbContext(
            opts.Options,
            new FixedSchemaResolver("sales"),
            new DesignTimeTenantContext());
    }

    // ── Design-time stubs ─────────────────────────────────────────────────────

    private sealed class FixedSchemaResolver(string schema) : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => schema;
    }

    /// <summary>
    /// Stub tenant context used only during EF design-time migration generation.
    /// The global query filter references CurrentTenantId as a closure over the
    /// ITenantContext instance — using "__design__" means the filter compiles
    /// correctly without a real HTTP request.
    /// </summary>
    private sealed class DesignTimeTenantContext : ITenantContext
    {
        public string TenantSlug => "__design__";
        public bool IsResolved => true;
    }
}
