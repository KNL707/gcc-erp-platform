using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace IESEnterprise.EnterpriseStructure.Infrastructure.Persistence;

public sealed class EnterpriseStructureDbContextFactory
    : IDesignTimeDbContextFactory<EnterpriseStructureDbContext>
{
    public EnterpriseStructureDbContext CreateDbContext(string[] args)
    {
        var apiPath = Path.Combine(Directory.GetCurrentDirectory(),
            "..", "..", "Presentation", "IESEnterprise.Api");

        var config = new ConfigurationBuilder()
            .SetBasePath(Path.GetFullPath(apiPath))
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        var connString = config.GetConnectionString("EnterpriseStructureDb")
            ?? "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=sa@2026;TrustServerCertificate=True;";

        var opts = new DbContextOptionsBuilder<EnterpriseStructureDbContext>();
        opts.UseSqlServer(connString, sql =>
            sql.MigrationsHistoryTable(
                "__EnterpriseStructureMigrationsHistory",
                "enterprise"));

        return new EnterpriseStructureDbContext(opts.Options);
    }
}