using IESEnterprise.EnterpriseStructure.Domain.Aggregates;
using IESEnterprise.EnterpriseStructure.Infrastructure.Persistence.Configurations;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.EnterpriseStructure.Infrastructure.Persistence;

/// <summary>
/// EF Core DbContext for the EnterpriseStructure bounded context.
/// Schema: "enterprise" within the tenant's dedicated Silo database.
/// </summary>
public sealed class EnterpriseDbContext : DbContext
{
    private readonly string _schema;

    public EnterpriseDbContext(
        DbContextOptions<EnterpriseDbContext> options,
        ITenantSchemaResolver schemaResolver)
        : base(options)
    {
        _schema = schemaResolver.Resolve("enterprise");
    }

    public DbSet<Enterprise> Enterprises => Set<Enterprise>();
    public DbSet<LegalEntity> LegalEntities => Set<LegalEntity>();
    public DbSet<BusinessUnit> BusinessUnits => Set<BusinessUnit>();
    public DbSet<Division> Divisions => Set<Division>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(_schema);
        modelBuilder.ApplyConfiguration(new EnterpriseConfiguration());
        modelBuilder.ApplyConfiguration(new LegalEntityConfiguration());
        modelBuilder.ApplyConfiguration(new BusinessUnitConfiguration());
        modelBuilder.ApplyConfiguration(new DivisionConfiguration());
    }
}
