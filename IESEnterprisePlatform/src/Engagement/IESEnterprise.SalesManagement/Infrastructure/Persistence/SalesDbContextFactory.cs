using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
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
    /// Stub satisfying ITenantContext at design-time (dotnet ef migrations add).
    /// The global query filter closes over CurrentTenantId — this stub provides
    /// a deterministic value so EF can snapshot the model without an HTTP request.
    /// </summary>
    private sealed class DesignTimeTenantContext : ITenantContext
    {
        private static readonly TenantId DesignTenantId = new(Guid.Empty);

        public TenantId CurrentTenantId  => DesignTenantId;
        public string CurrentTenantSlug  => "__design__";
        public bool IsResolved           => true;
    }
}
