using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

internal sealed class PaymentTermConfiguration : IEntityTypeConfiguration<PaymentTerm>
{
    public void Configure(EntityTypeBuilder<PaymentTerm> builder)
    {
        builder.ToTable("PaymentTerms");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new PaymentTermId(v))
            .ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.Code).IsRequired().HasMaxLength(30);
        builder.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.NetDays).IsRequired();
        builder.Property(x => x.EarlyPayDiscountPercent).HasPrecision(9, 4);
        builder.Property(x => x.EarlyPayDiscountDays);
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();
    }
}

internal sealed class SalesLookupConfiguration : IEntityTypeConfiguration<SalesLookup>
{
    public void Configure(EntityTypeBuilder<SalesLookup> builder)
    {
        builder.ToTable("SalesLookups");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new SalesLookupId(v))
            .ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));

        builder.Property(x => x.Category).IsRequired().HasMaxLength(40);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(40);
        builder.Property(x => x.DisplayName).IsRequired().HasMaxLength(200);
        builder.Property(x => x.SortOrder).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.IsSystemSeed).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.Category, x.Code }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.Category });
    }
}
