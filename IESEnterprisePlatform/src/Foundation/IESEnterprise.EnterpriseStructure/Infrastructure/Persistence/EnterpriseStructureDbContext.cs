using IESEnterprise.EnterpriseStructure.Domain.Aggregates;
using IESEnterprise.EnterpriseStructure.Domain.Ports.Repositories;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.EnterpriseStructure.Infrastructure.Persistence.Configurations;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.EnterpriseStructure.Infrastructure.Persistence;

public sealed class EnterpriseStructureDbContext(
    DbContextOptions<EnterpriseStructureDbContext> options)
    : DbContext(options)
{
    public DbSet<Enterprise> Enterprises => Set<Enterprise>();
    public DbSet<Division> Divisions => Set<Division>();
    public DbSet<BusinessUnit> BusinessUnits => Set<BusinessUnit>();
    public DbSet<LegalEntity> LegalEntities => Set<LegalEntity>();
    public DbSet<LegalReportingUnit> LegalReportingUnits => Set<LegalReportingUnit>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<DocumentNumberingConfig> DocumentNumberingConfigs => Set<DocumentNumberingConfig>();

    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfiguration(new EnterpriseConfiguration());
        modelBuilder.ApplyConfiguration(new DivisionConfiguration());
        modelBuilder.ApplyConfiguration(new BusinessUnitConfiguration());
        modelBuilder.ApplyConfiguration(new LegalEntityConfiguration());
        modelBuilder.ApplyConfiguration(new LegalReportingUnitConfiguration());
        modelBuilder.ApplyConfiguration(new DepartmentConfiguration());
        modelBuilder.ApplyConfiguration(new DepartmentAssignmentConfiguration());
        modelBuilder.ApplyConfiguration(new DocumentNumberingConfigConfiguration());
    }
}