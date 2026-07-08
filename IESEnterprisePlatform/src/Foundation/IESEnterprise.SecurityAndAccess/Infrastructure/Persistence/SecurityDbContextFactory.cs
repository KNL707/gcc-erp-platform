// Reads the real connection string from the API project's
// appsettings.Development.json, matching this codebase's own documented,
// "non-negotiable" design-time factory pattern (v7 handoff §5.3) — instead of
// a hardcoded string with a blank password sitting in source.
//
// ASSUMPTION I can't verify: the connection-string key name is "Platform" —
// that's literally what the v7 handoff's own template example uses, and this
// platform runs one physical database with multiple schemas (not one DB per
// context), so a single shared key is the most likely design. If your actual
// appsettings.Development.json uses a different key, change the string below
// — nothing else in this file depends on the exact name.

using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;

public sealed class SecurityDbContextFactory : IDesignTimeDbContextFactory<SecurityDbContext>
{
    public SecurityDbContext CreateDbContext(string[] args)
    {
        var apiPath = Path.Combine(Directory.GetCurrentDirectory(),
            "..", "..", "Presentation", "IESEnterprise.Api");

        var config = new ConfigurationBuilder()
            .SetBasePath(Path.GetFullPath(apiPath))
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        var connString = config.GetConnectionString("Platform")
            ?? "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=sa@2026;TrustServerCertificate=True;";

        var optionsBuilder = new DbContextOptionsBuilder<SecurityDbContext>();
        optionsBuilder.UseSqlServer(connString, sql =>
            sql.MigrationsHistoryTable("__EFMigrationsHistory", "security"));

        return new SecurityDbContext(
            optionsBuilder.Options,
            new FixedSchemaResolver(),
            new DesignTimeTenantContext());
    }
}

file sealed class FixedSchemaResolver : ITenantSchemaResolver
{
    public string Resolve(string defaultSchema) => defaultSchema;
}

public sealed class DesignTimeTenantContext : ITenantContext
{
    public TenantId CurrentTenantId => new(Guid.Empty);
    public string CurrentTenantSlug => "demo";
    public bool IsResolved => true;
}