
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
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
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables().Build();


        var connString = config.GetConnectionString("Platform")
            ?? "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=sa@2026;TrustServerCertificate=True;";

        var opts = new DbContextOptionsBuilder<MarketingDbContext>();
        opts.UseSqlServer(connString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", "marketing"));

        return new MarketingDbContext(
            opts.Options,
            new FixedSchemaResolver("marketing"),
            new DesignTimeTenantContext());
    }

    // ITenantSchemaResolver namespace: IESEnterprise.Platform.Multitenancy (no .Abstractions)
    private sealed class FixedSchemaResolver(string schema) : ITenantSchemaResolver
    {
        public string Resolve(string contextShortName) => schema;
    }

    // ITenantContext: CurrentTenantId → TenantId, CurrentTenantSlug → string, IsResolved → bool
    private sealed class DesignTimeTenantContext : ITenantContext
    {
        public TenantId CurrentTenantId => new(Guid.Empty);
        public string CurrentTenantSlug => "__design__";
        public bool IsResolved => true;
    }
}