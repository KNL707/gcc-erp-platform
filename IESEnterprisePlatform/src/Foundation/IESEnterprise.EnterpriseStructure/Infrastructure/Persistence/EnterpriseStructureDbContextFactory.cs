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

        // FIXED — was config.GetConnectionString("EnterpriseStructureDb"), a key that
        // has never existed in appsettings.Development.json (only Platform/Pool/rabbitmq
        // do). This meant GetConnectionString always silently returned null and every
        // `dotnet ef database update` for this context silently fell through to the
        // hardcoded IES_Enterprise_Model default, regardless of any config edits —
        // explains why the enterprise schema was never actually created in
        // IES_Enterprise_IesStrategy despite repeated "up to date" success messages.
        var connString = config.GetConnectionString("Platform")
            ?? "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=sa@2026;TrustServerCertificate=True;";

        var opts = new DbContextOptionsBuilder<EnterpriseStructureDbContext>();
        opts.UseSqlServer(connString, sql =>
            sql.MigrationsHistoryTable(
                "__EnterpriseStructureMigrationsHistory",
                "enterprise"));

        return new EnterpriseStructureDbContext(opts.Options);
    }
}