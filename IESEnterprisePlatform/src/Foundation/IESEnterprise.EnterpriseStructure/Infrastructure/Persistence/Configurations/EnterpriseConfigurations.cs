using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.EnterpriseStructure.Domain.Aggregates;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;

namespace IESEnterprise.EnterpriseStructure.Infrastructure.Persistence.Configurations;

// =============================================================================
// ENTERPRISE
// =============================================================================

internal sealed class EnterpriseConfiguration : IEntityTypeConfiguration<Enterprise>
{
    public void Configure(EntityTypeBuilder<Enterprise> builder)
    {
        builder.ToTable("Enterprises", "enterprise");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .HasColumnName("EnterpriseId")
            .HasConversion(id => id.Value, value => new EnterpriseId(value))
            .ValueGeneratedNever();

        builder.Property(e => e.TenantId)
            .HasColumnName("TenantId")
            .HasConversion(id => id.Value, value => new TenantId(value))
            .IsRequired();

        builder.Property(e => e.Name)
            .HasColumnName("Name")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(e => e.Description)
            .HasColumnName("Description")
            .IsRequired(false);

        builder.Property(e => e.InitialisedAt)
            .HasColumnName("InitialisedAt")
            .IsRequired();

        builder.HasIndex(e => e.TenantId)
            .HasDatabaseName("IX_Enterprises_TenantId");

        builder.Ignore(e => e.DomainEvents);
    }
}

// =============================================================================
// DIVISION
// =============================================================================

internal sealed class DivisionConfiguration : IEntityTypeConfiguration<Division>
{
    public void Configure(EntityTypeBuilder<Division> builder)
    {
        builder.ToTable("Divisions", "enterprise");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Id)
            .HasColumnName("DivisionId")
            .HasConversion(id => id.Value, value => new DivisionId(value))
            .ValueGeneratedNever();

        builder.Property(d => d.TenantId)
            .HasColumnName("TenantId")
            .HasConversion(id => id.Value, value => new TenantId(value))
            .IsRequired();

        builder.Property(d => d.EnterpriseId)
            .HasColumnName("EnterpriseId")
            .HasConversion(id => id.Value, value => new EnterpriseId(value))
            .IsRequired();

        // Self-referencing FK — nullable, root Divisions have NULL ParentDivisionId
        builder.Property(d => d.ParentDivisionId)
            .HasColumnName("ParentDivisionId")
            .HasConversion(
                id => id == null ? (Guid?)null : id.Value,
                value => value == null ? null : new DivisionId(value.Value))
            .IsRequired(false);

        builder.Property(d => d.Name)
            .HasColumnName("Name")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(d => d.Description)
            .HasColumnName("Description")
            .IsRequired(false);

        // Status stored as string for human-readable migrations
        builder.Property(d => d.Status)
            .HasColumnName("Status")
            .HasMaxLength(20)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(d => d.Depth)
            .HasColumnName("Depth")
            .IsRequired();

        builder.Property(d => d.CreatedAt)
            .HasColumnName("CreatedAt")
            .IsRequired();

        // Self-referencing relationship — no cascade delete
        builder.HasOne<Division>()
            .WithMany()
            .HasForeignKey(d => d.ParentDivisionId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => new { d.TenantId, d.EnterpriseId })
            .HasDatabaseName("IX_Divisions_TenantId_EnterpriseId");

        builder.HasIndex(d => new { d.TenantId, d.ParentDivisionId })
            .HasDatabaseName("IX_Divisions_TenantId_ParentDivisionId");

        builder.Ignore(d => d.DomainEvents);
    }
}

// =============================================================================
// BUSINESS UNIT
// =============================================================================

internal sealed class BusinessUnitConfiguration : IEntityTypeConfiguration<BusinessUnit>
{
    public void Configure(EntityTypeBuilder<BusinessUnit> builder)
    {
        builder.ToTable("BusinessUnits", "enterprise");

        builder.HasKey(bu => bu.Id);

        builder.Property(bu => bu.Id)
            .HasColumnName("BusinessUnitId")
            .HasConversion(id => id.Value, value => new BusinessUnitId(value))
            .ValueGeneratedNever();

        builder.Property(bu => bu.TenantId)
            .HasColumnName("TenantId")
            .HasConversion(id => id.Value, value => new TenantId(value))
            .IsRequired();

        // NEW: DivisionId — NOT NULL, organisational lens
        builder.Property(bu => bu.DivisionId)
            .HasColumnName("DivisionId")
            .HasConversion(id => id.Value, value => new DivisionId(value))
            .IsRequired();

        // UNCHANGED: LegalReportingUnitId — legal/tax lens
        builder.Property(bu => bu.LegalReportingUnitId)
            .HasColumnName("LegalReportingUnitId")
            .HasConversion(id => id.Value, value => new LegalReportingUnitId(value))
            .IsRequired();

        builder.Property(bu => bu.Name)
            .HasColumnName("Name")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(bu => bu.Description)
            .HasColumnName("Description")
            .IsRequired(false);

        builder.Property(bu => bu.IsActive)
            .HasColumnName("IsActive")
            .IsRequired();

        builder.Property(bu => bu.CreatedAt)
            .HasColumnName("CreatedAt")
            .IsRequired();

        builder.Property(x => x.IsPrimary).IsRequired();

        // At most one primary per tenant, enforced at the DB level regardless of
        // what application code does or doesn't get right.
        builder.HasIndex(x => x.TenantId)
            .HasFilter("[IsPrimary] = 1")
            .IsUnique();


        // FK to Division — Restrict (no cascade — Division deactivation is separate)
        builder.HasOne<Division>()
            .WithMany()
            .HasForeignKey(bu => bu.DivisionId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(bu => new { bu.TenantId, bu.DivisionId })
            .HasDatabaseName("IX_BusinessUnits_TenantId_DivisionId");

        builder.HasIndex(bu => new { bu.TenantId, bu.LegalReportingUnitId })
            .HasDatabaseName("IX_BusinessUnits_TenantId_LegalReportingUnitId");

        builder.Ignore(bu => bu.DomainEvents);
    }
}

// =============================================================================
// LEGAL ENTITY
// =============================================================================

internal sealed class LegalEntityConfiguration : IEntityTypeConfiguration<LegalEntity>
{
    public void Configure(EntityTypeBuilder<LegalEntity> builder)
    {
        builder.ToTable("LegalEntities", "enterprise");

        builder.HasKey(le => le.Id);

        builder.Property(le => le.Id)
            .HasColumnName("LegalEntityId")
            .HasConversion(id => id.Value, value => new LegalEntityId(value))
            .ValueGeneratedNever();

        builder.Property(le => le.TenantId)
            .HasColumnName("TenantId")
            .HasConversion(id => id.Value, value => new TenantId(value))
            .IsRequired();

        builder.Property(le => le.EnterpriseId)
            .HasColumnName("EnterpriseId")
            .HasConversion(id => id.Value, value => new EnterpriseId(value))
            .IsRequired();

        builder.Property(le => le.Name)
            .HasColumnName("Name")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(le => le.IsActive)
            .HasColumnName("IsActive")
            .IsRequired();

        builder.Property(le => le.RegisteredAt)
            .HasColumnName("RegisteredAt")
            .IsRequired();

        builder.HasIndex(le => new { le.TenantId, le.EnterpriseId })
            .HasDatabaseName("IX_LegalEntities_TenantId_EnterpriseId");

        builder.Ignore(le => le.DomainEvents);
    }
}

// =============================================================================
// LEGAL REPORTING UNIT
// =============================================================================

internal sealed class LegalReportingUnitConfiguration
    : IEntityTypeConfiguration<LegalReportingUnit>
{
    public void Configure(EntityTypeBuilder<LegalReportingUnit> builder)
    {
        builder.ToTable("LegalReportingUnits", "enterprise");

        builder.HasKey(lru => lru.Id);

        builder.Property(lru => lru.Id)
            .HasColumnName("LegalReportingUnitId")
            .HasConversion(id => id.Value, value => new LegalReportingUnitId(value))
            .ValueGeneratedNever();

        builder.Property(lru => lru.TenantId)
            .HasColumnName("TenantId")
            .HasConversion(id => id.Value, value => new TenantId(value))
            .IsRequired();

        builder.Property(lru => lru.LegalEntityId)
            .HasColumnName("LegalEntityId")
            .HasConversion(id => id.Value, value => new LegalEntityId(value))
            .IsRequired();

        builder.Property(lru => lru.Name)
            .HasColumnName("Name")
            .HasMaxLength(255)
            .IsRequired();

        // JurisdictionCode enum stored as string
        builder.Property(lru => lru.JurisdictionCode)
            .HasColumnName("IdentifyingJurisdiction")
            .HasMaxLength(3)
            .HasConversion<string>()
            .IsRequired();
                
        var taxRegistrationNumberConverter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<TaxRegistrationNumber, string>(
                                                trn => trn.Value,
                                                value => new TaxRegistrationNumber(value)
                                            );

        // 2. Apply it to your property configuration
        builder.Property(lru => lru.TaxRegistrationNumber)
            .HasColumnName("TaxRegistrationNumber")
            .HasMaxLength(15)
            .HasConversion(taxRegistrationNumberConverter)
            .IsRequired();
    

        // NOTE: The conversion above uses UAE as a placeholder for EF materialisation.
        // The actual jurisdiction is stored separately in IdentifyingJurisdiction column
        // and validated at the domain layer when TaxRegistrationNumber.Create() is called
        // in the command handler with the correct jurisdiction.

        builder.Property(lru => lru.TaxJurisdiction)
            .HasColumnName("TaxJurisdiction")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(lru => lru.AddressLine1)
            .HasColumnName("AddressLine1")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(lru => lru.AddressLine2)
            .HasColumnName("AddressLine2")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(lru => lru.City)
            .HasColumnName("City")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(lru => lru.Country)
            .HasColumnName("Country")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(lru => lru.PostalCode)
            .HasColumnName("PostalCode")
            .HasMaxLength(20)
            .IsRequired(false);

        builder.Property(lru => lru.IsActive)
            .HasColumnName("IsActive")
            .IsRequired();

        builder.Property(lru => lru.RegisteredAt)
            .HasColumnName("RegisteredAt")
            .IsRequired();

        builder.HasIndex(lru => new { lru.TenantId, lru.LegalEntityId })
            .HasDatabaseName("IX_LegalReportingUnits_TenantId_LegalEntityId");

        builder.HasIndex(lru => new { lru.TenantId, lru.TaxRegistrationNumber })
            .HasDatabaseName("IX_LegalReportingUnits_TenantId_TRN")
            .IsUnique();

        builder.Ignore(lru => lru.DomainEvents);
    }
}

// =============================================================================
// DEPARTMENT
// =============================================================================

internal sealed class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ToTable("Departments", "enterprise");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Id)
            .HasColumnName("DepartmentId")
            .HasConversion(id => id.Value, value => new DepartmentId(value))
            .ValueGeneratedNever();

        builder.Property(d => d.TenantId)
            .HasColumnName("TenantId")
            .HasConversion(id => id.Value, value => new TenantId(value))
            .IsRequired();

        builder.Property(d => d.EnterpriseId)
            .HasColumnName("EnterpriseId")
            .HasConversion(id => id.Value, value => new EnterpriseId(value))
            .IsRequired();

        builder.Property(d => d.Code)
            .HasColumnName("Code")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(d => d.Name)
            .HasColumnName("Name")
            .HasMaxLength(255)
            .IsRequired();

        // ScopeType enum stored as string — human readable in DB
        builder.Property(d => d.ScopeType)
            .HasColumnName("ScopeType")
            .HasMaxLength(50)
            .HasConversion<string>()
            .IsRequired();

        // CostCenterCode VO — stored as plain VARCHAR
        builder.Property(d => d.CostCenterCode)
            .HasColumnName("CostCenterCode")
            .HasMaxLength(50)
            .HasConversion(
                cc => cc.Value,
                value => CostCenterCode.Create(value))
            .IsRequired();

        builder.Property(d => d.IsActive)
            .HasColumnName("IsActive")
            .IsRequired();

        builder.Property(d => d.CreatedAt)
            .HasColumnName("CreatedAt")
            .IsRequired();

        // Owned collection — DepartmentAssignment is NOT a separate DbSet
        builder.HasMany(d => d.Assignments)
            .WithOne()
            .HasForeignKey(a => a.DepartmentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(d => new { d.TenantId, d.EnterpriseId })
            .HasDatabaseName("IX_Departments_TenantId_EnterpriseId");

        builder.HasIndex(d => new { d.TenantId, d.Code })
            .HasDatabaseName("IX_Departments_TenantId_Code")
            .IsUnique();

        builder.Ignore(d => d.DomainEvents);
    }
}

// =============================================================================
// DEPARTMENT ASSIGNMENT
// =============================================================================

internal sealed class DepartmentAssignmentConfiguration
    : IEntityTypeConfiguration<DepartmentAssignment>
{
    public void Configure(EntityTypeBuilder<DepartmentAssignment> builder)
    {
        builder.ToTable("DepartmentAssignments", "enterprise");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Id)
            .HasColumnName("AssignmentId")
            .HasConversion(id => id.Value, value => new DepartmentAssignmentId(value))
            .ValueGeneratedNever();

        builder.Property(a => a.TenantId)
            .HasColumnName("TenantId")
            .HasConversion(id => id.Value, value => new TenantId(value))
            .IsRequired();

        builder.Property(a => a.DepartmentId)
            .HasColumnName("DepartmentId")
            .HasConversion(id => id.Value, value => new DepartmentId(value))
            .IsRequired();

        // BusinessUnitId stored as plain Guid — NO FK constraint to BusinessUnits.
        // Cross-aggregate reference. Integrity enforced at application layer.
        builder.Property(a => a.BusinessUnitId)
            .HasColumnName("AssignedBusinessUnitId")
            .HasConversion(id => id.Value, value => new BusinessUnitId(value))
            .IsRequired();

        builder.Property(a => a.IsActive)
            .HasColumnName("IsActive")
            .IsRequired();

        builder.Property(a => a.AssignedAt)
            .HasColumnName("AssignedAt")
            .IsRequired();

        builder.HasIndex(a => new { a.TenantId, a.DepartmentId })
            .HasDatabaseName("IX_DepartmentAssignments_TenantId_DepartmentId");

        builder.HasIndex(a => new { a.TenantId, a.BusinessUnitId })
            .HasDatabaseName("IX_DepartmentAssignments_TenantId_BusinessUnitId");
    }
}
