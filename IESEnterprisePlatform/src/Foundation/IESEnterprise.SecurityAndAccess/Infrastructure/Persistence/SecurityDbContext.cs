using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.SecurityAndAccess.Domain.Aggregates;
using IESEnterprise.SecurityAndAccess.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SecurityAndAccess.Infrastructure.Persistence;

/// <summary>
/// EF Core DbContext for the SecurityAndAccess bounded context.
/// Schema: "security" within the tenant's dedicated Silo database.
/// Connection string resolved per-tenant via ITenantConnectionResolver.
/// </summary>
public sealed class SecurityDbContext : DbContext
{
    private readonly string _schema;

    public SecurityDbContext(
        DbContextOptions<SecurityDbContext> options,
        ITenantSchemaResolver schemaResolver)
        : base(options)
    {
        _schema = schemaResolver.Resolve("security");
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<ApplicationRole> ApplicationRoles => Set<ApplicationRole>();
    public DbSet<DataAccessPolicy> DataAccessPolicies => Set<DataAccessPolicy>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(_schema);
        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new ApplicationRoleConfiguration());
        modelBuilder.ApplyConfiguration(new DataAccessPolicyConfiguration());
    }
}
