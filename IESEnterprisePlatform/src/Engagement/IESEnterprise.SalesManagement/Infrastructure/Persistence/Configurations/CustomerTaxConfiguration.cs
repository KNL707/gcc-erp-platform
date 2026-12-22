using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Entities;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

internal static class TaxValueConverters
{
    public static readonly ValueConverter<VatTreatment, string> VatTreatment =
        new(v => v.ToString(), v => Enum.Parse<VatTreatment>(v));
    public static readonly ValueConverter<TaxJurisdiction, string> Jurisdiction =
        new(v => v.ToString(), v => Enum.Parse<TaxJurisdiction>(v));
    public static readonly ValueConverter<TaxRegistrationKind, string> Kind =
        new(v => v.ToString(), v => Enum.Parse<TaxRegistrationKind>(v));
}

internal sealed class CustomerTaxProfileConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.Property(x => x.VatTreatment)
            .HasConversion(TaxValueConverters.VatTreatment)
            .HasMaxLength(30)
            .HasDefaultValue(VatTreatment.Standard);
    }
}

internal sealed class CustomerTaxRegistrationConfiguration : IEntityTypeConfiguration<CustomerTaxRegistration>
{
    public void Configure(EntityTypeBuilder<CustomerTaxRegistration> builder)
    {
        builder.ToTable("CustomerTaxRegistrations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.Property(x => x.CustomerId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new CustomerId(v));

        builder.Property(x => x.Jurisdiction)
            .HasConversion(TaxValueConverters.Jurisdiction)
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(x => x.Kind)
            .HasConversion(TaxValueConverters.Kind)
            .HasMaxLength(30)
            .IsRequired();
        builder.Property(x => x.Number).IsRequired().HasMaxLength(50);
        builder.Property(x => x.ValidFrom);
        builder.Property(x => x.ValidTo);
        builder.Property(x => x.IsVerified).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.CustomerId })
            .HasDatabaseName("IX_CustomerTaxRegistrations_Tenant_Customer");
        builder.HasIndex(x => new { x.TenantId, x.Jurisdiction, x.Number })
            .HasDatabaseName("IX_CustomerTaxRegistrations_Tenant_Juris_Number");
    }
}

internal sealed class CustomerTaxExemptionConfiguration : IEntityTypeConfiguration<CustomerTaxExemption>
{
    public void Configure(EntityTypeBuilder<CustomerTaxExemption> builder)
    {
        builder.ToTable("CustomerTaxExemptions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.Property(x => x.CustomerId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new CustomerId(v));

        builder.Property(x => x.CertificateNumber).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Reason).IsRequired().HasMaxLength(500);
        builder.Property(x => x.IssuingBody).HasMaxLength(200);
        builder.Property(x => x.ValidFrom).IsRequired();
        builder.Property(x => x.ValidTo).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.CustomerId })
            .HasDatabaseName("IX_CustomerTaxExemptions_Tenant_Customer");
    }
}
