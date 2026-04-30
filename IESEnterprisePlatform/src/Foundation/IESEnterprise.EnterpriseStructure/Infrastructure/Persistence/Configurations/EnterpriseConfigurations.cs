using IESEnterprise.EnterpriseStructure.Domain.Aggregates;
using IESEnterprise.EnterpriseStructure.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.EnterpriseStructure.Infrastructure.Persistence.Configurations;

internal sealed class EnterpriseConfiguration : IEntityTypeConfiguration<Enterprise>
{
    public void Configure(EntityTypeBuilder<Enterprise> builder)
    {
        builder.ToTable("Enterprises");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id)
            .HasConversion(id => id.Value, v => new EnterpriseId(v))
            .HasColumnName("EnterpriseId");
        builder.Property(e => e.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId").IsRequired();
        builder.Property(e => e.Name).HasMaxLength(200).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(500);
        builder.Property(e => e.InitialisedAt).IsRequired();
        builder.HasIndex(e => e.TenantId).IsUnique()
            .HasDatabaseName("UX_Enterprises_TenantId");
    }
}

internal sealed class LegalEntityConfiguration : IEntityTypeConfiguration<LegalEntity>
{
    public void Configure(EntityTypeBuilder<LegalEntity> builder)
    {
        builder.ToTable("LegalEntities");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id)
            .HasConversion(id => id.Value, v => new LegalEntityId(v))
            .HasColumnName("LegalEntityId");
        builder.Property(e => e.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId").IsRequired();
        builder.Property(e => e.EnterpriseId)
            .HasConversion(id => id.Value, v => new EnterpriseId(v))
            .HasColumnName("EnterpriseId").IsRequired();
        builder.Property(e => e.Name).HasMaxLength(200).IsRequired();
        builder.Property(e => e.IdentifyingJurisdiction)
            .HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(e => e.IsActive).IsRequired();
        builder.Property(e => e.RegisteredAt).IsRequired();

        // TaxRegistrationNumber — owned type
        builder.OwnsOne(e => e.TaxRegistrationNumber, trn =>
        {
            trn.Property(t => t.Value).HasColumnName("TaxRegistrationNumber").HasMaxLength(50).IsRequired();
            trn.Property(t => t.Jurisdiction).HasConversion<string>()
                .HasColumnName("TaxJurisdiction").HasMaxLength(30).IsRequired();
        });

        // Address — owned type
        builder.OwnsOne(e => e.RegisteredAddress, addr =>
        {
            addr.Property(a => a.Line1).HasColumnName("AddressLine1").HasMaxLength(200).IsRequired();
            addr.Property(a => a.Line2).HasColumnName("AddressLine2").HasMaxLength(200);
            addr.Property(a => a.City).HasColumnName("City").HasMaxLength(100).IsRequired();
            addr.Property(a => a.Country).HasColumnName("Country").HasMaxLength(100).IsRequired();
            addr.Property(a => a.PostalCode).HasColumnName("PostalCode").HasMaxLength(20);
        });

        // LegalReportingUnits — owned collection
        builder.OwnsMany(e => e.ReportingUnits, ru =>
        {
            ru.ToTable("LegalReportingUnits");
            ru.WithOwner().HasForeignKey("LegalEntityId");
            ru.Property(r => r.Id).HasColumnName("ReportingUnitId");
            ru.Property(r => r.LegalEntityId)
                .HasConversion(id => id.Value, v => new LegalEntityId(v));
            ru.Property(r => r.Name).HasMaxLength(200).IsRequired();
            ru.Property(r => r.IsPrimary).IsRequired();
            ru.Property(r => r.CreatedAt).IsRequired();
        });

        builder.HasIndex(e => new { e.TenantId, e.EnterpriseId })
            .HasDatabaseName("IX_LegalEntities_Tenant_Enterprise");
    }
}

internal sealed class BusinessUnitConfiguration : IEntityTypeConfiguration<BusinessUnit>
{
    public void Configure(EntityTypeBuilder<BusinessUnit> builder)
    {
        builder.ToTable("BusinessUnits");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id)
            .HasConversion(id => id.Value, v => new BusinessUnitId(v))
            .HasColumnName("BusinessUnitId");
        builder.Property(b => b.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId").IsRequired();
        builder.Property(b => b.DefaultLegalEntityId)
            .HasConversion(id => id.Value, v => new LegalEntityId(v))
            .HasColumnName("DefaultLegalEntityId").IsRequired();
        builder.Property(b => b.DivisionId)
            .HasConversion(id => id == null ? Guid.Empty : id.Value, v => v == Guid.Empty ? null : new DivisionId(v))
            .HasColumnName("DivisionId");
        builder.Property(b => b.PrimaryLedgerId)
            .HasConversion(id => id == null ? Guid.Empty : id.Value, v => v == Guid.Empty ? null : new LedgerId(v))
            .HasColumnName("PrimaryLedgerId");
        builder.Property(b => b.Name).HasMaxLength(200).IsRequired();
        builder.Property(b => b.Description).HasMaxLength(500);
        builder.Property(b => b.IsActive).IsRequired();
        builder.Property(b => b.CreatedAt).IsRequired();

        // EnabledFunctions stored as comma-separated string
        builder.Property<string>("EnabledFunctionsRaw")
            .HasColumnName("EnabledFunctions").HasMaxLength(2000);
        builder.Ignore(b => b.EnabledFunctions);

        builder.HasIndex(b => new { b.TenantId, b.IsActive })
            .HasDatabaseName("IX_BusinessUnits_Tenant_Active");
        builder.HasIndex(b => b.DefaultLegalEntityId)
            .HasDatabaseName("IX_BusinessUnits_LegalEntity");
    }
}

internal sealed class DivisionConfiguration : IEntityTypeConfiguration<Division>
{
    public void Configure(EntityTypeBuilder<Division> builder)
    {
        builder.ToTable("Divisions");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id)
            .HasConversion(id => id.Value, v => new DivisionId(v))
            .HasColumnName("DivisionId");
        builder.Property(d => d.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId").IsRequired();
        builder.Property(d => d.ParentDivisionId)
            .HasConversion(id => id == null ? Guid.Empty : id.Value, v => v == Guid.Empty ? null : new DivisionId(v))
            .HasColumnName("ParentDivisionId");
        builder.Property(d => d.Name).HasMaxLength(200).IsRequired();
        builder.Property(d => d.Description).HasMaxLength(500);
        builder.Property(d => d.CreatedAt).IsRequired();
        builder.HasIndex(d => d.TenantId)
            .HasDatabaseName("IX_Divisions_TenantId");
    }
}
