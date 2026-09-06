using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace IESEnterprise.ActivityLog.Infrastructure.Persistence;

public sealed class ActivityLogDbContextFactory : IDesignTimeDbContextFactory<ActivityLogDbContext>
{
    public ActivityLogDbContext CreateDbContext(string[] args)
    {
        var apiPath = Path.Combine(Directory.GetCurrentDirectory(),
            "..", "..", "Presentation", "IESEnterprise.Api");

        var config = new ConfigurationBuilder()
            .SetBasePath(Path.GetFullPath(apiPath))
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables().Build();

        var connString = config.GetConnectionString("Platform")
            ?? "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=;TrustServerCertificate=True;";

        var opts = new DbContextOptionsBuilder<ActivityLogDbContext>();
        opts.UseSqlServer(connString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", "activitylog"));
        // Standard "__EFMigrationsHistory" name — NOT a custom one.
        // This is exactly the mistake documented as issue N5 (v16) on
        // EnterpriseStructureExtensions.cs, which caused a real
        // migration-history desync on IES_Enterprise_Pool. Do not repeat it.

        return new ActivityLogDbContext(opts.Options, new FixedSchemaResolver("activitylog"));
    }

    private sealed class FixedSchemaResolver(string schema) : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => schema;
    }
}