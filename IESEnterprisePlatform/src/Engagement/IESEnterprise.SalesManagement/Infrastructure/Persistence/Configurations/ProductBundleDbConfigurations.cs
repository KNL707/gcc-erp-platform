using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

// Same discipline as ProductDbConfigurations.cs — NO HasQueryFilter().

public sealed class ProductBundleConfiguration : IEntityTypeConfiguration<ProductBundle>
{
    public void Configure(EntityTypeBuilder<ProductBundle> builder)
    {
        builder.ToTable("ProductBundles");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(SalesCpqValueConverters.ProductBundleIdConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(SalesCpqValueConverters.TenantIdConverter);
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });

        builder.Property(x => x.ParentProductId)
            .IsRequired()
            .HasConversion(SalesCpqValueConverters.ProductIdConverter);
        builder.HasIndex(x => x.ParentProductId);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(255);
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.RollUpPricingBehavior).IsRequired().HasConversion<string>().HasMaxLength(30);

        // Relationship declared ONCE, from the owner (ProductBundle) side —
        // NO HasOne<ProductBundle>() in ProductBundleComponentConfiguration.
        builder.HasMany(x => x.Components)
            .WithOne()
            .HasForeignKey("ProductBundleId")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Components).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(x => x.DomainEvents);
    }
}

public sealed class ProductBundleComponentConfiguration : IEntityTypeConfiguration<ProductBundleComponent>
{
    public void Configure(EntityTypeBuilder<ProductBundleComponent> builder)
    {
        builder.ToTable("ProductBundleComponents");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(SalesCpqValueConverters.ProductBundleComponentIdConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.ProductBundleId)
            .IsRequired()
            .HasConversion(SalesCpqValueConverters.ProductBundleIdConverter);
        builder.HasIndex(x => x.ProductBundleId);

        builder.Property(x => x.ComponentProductId)
            .IsRequired()
            .HasConversion(SalesCpqValueConverters.ProductIdConverter);
        builder.HasIndex(x => x.ComponentProductId);

        builder.Property(x => x.DefaultQuantity).IsRequired().HasPrecision(18, 4);
        builder.Property(x => x.MinQuantity).HasPrecision(18, 4);
        builder.Property(x => x.MaxQuantity).HasPrecision(18, 4);
        builder.Property(x => x.IsRequired).IsRequired();
        builder.Property(x => x.IsPriceRolledUp).IsRequired();
        builder.Property(x => x.SortOrder).IsRequired();

        // NO HasOne<ProductBundle>().WithMany() here — declared once, from
        // ProductBundleConfiguration.
    }
}