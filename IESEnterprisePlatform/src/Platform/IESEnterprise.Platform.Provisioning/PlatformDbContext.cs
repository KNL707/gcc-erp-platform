using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Configurations;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence;

/// <summary>
/// EF Core DbContext for the Platform database.
/// Stores the Tenant registry and MassTransit Outbox tables.
///
/// This is NOT a tenant-scoped context — it uses the platform
/// connection string, not ITenantConnectionResolver.
/// Schema: platform (hardcoded — not tenant-specific)
///
/// Connection string key: "Platform"
/// </summary>
public sealed class PlatformDbContext : DbContext
{
    private const string Schema = "platform";

    public PlatformDbContext(DbContextOptions<PlatformDbContext> options)
        : base(options) { }

    public DbSet<Tenant> Tenants => Set<Tenant>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfiguration(new TenantConfiguration());

        // MassTransit Outbox configuration would be added here if needed
    }
}
