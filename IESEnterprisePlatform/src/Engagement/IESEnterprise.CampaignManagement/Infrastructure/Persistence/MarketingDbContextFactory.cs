using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence;

public sealed class MarketingDbContextFactory : IDesignTimeDbContextFactory<MarketingDbContext>
{
    public MarketingDbContext CreateDbContext(string[] args)
    {
        var apiPath = Path.Combine(Directory.GetCurrentDirectory(),
            "..", "..", "Presentation", "IESEnterprise.Api");

        var config = new ConfigurationBuilder()
            .SetBasePath(Path.GetFullPath(apiPath))
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        var connString = config.GetConnectionString("Platform")
            ?? "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=;TrustServerCertificate=True;";

        var opts = new DbContextOptionsBuilder<MarketingDbContext>();
        opts.UseSqlServer(connString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", "marketing"));

        return new MarketingDbContext(opts.Options, new FixedSchemaResolver("marketing"));
    }

    private sealed class FixedSchemaResolver(string schema) : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => schema;
    }
}
