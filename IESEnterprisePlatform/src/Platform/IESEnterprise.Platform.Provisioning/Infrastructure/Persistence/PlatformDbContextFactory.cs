// src/Platform/IESEnterprise.Platform.Provisioning/Infrastructure/Persistence/PlatformDbContextFactory.cs

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for PlatformDbContext.
/// Used exclusively by EF Core CLI tools (dotnet ef migrations add/update).
/// Bypasses the application DI container — reads connection string directly
/// from appsettings.Development.json in the Api project.
/// Never used at runtime.
/// </summary>
public sealed class PlatformDbContextFactory : IDesignTimeDbContextFactory<PlatformDbContext>
{
    public PlatformDbContext CreateDbContext(string[] args)
    {
        // Walk up from Provisioning project to solution root, then into Api project
        var apiProjectPath = Path.Combine(
            Directory.GetCurrentDirectory(),
            "..", "..", "Presentation", "IESEnterprise.Api");

        var configuration = new ConfigurationBuilder()
            .SetBasePath(Path.GetFullPath(apiProjectPath))
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("Platform")
            ?? "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=sa@2026;TrustServerCertificate=True;";

        var optionsBuilder = new DbContextOptionsBuilder<PlatformDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
        {
            sql.MigrationsHistoryTable("__EFMigrationsHistory", "platform");
        });
                
        return new PlatformDbContext(optionsBuilder.Options);
    }
}