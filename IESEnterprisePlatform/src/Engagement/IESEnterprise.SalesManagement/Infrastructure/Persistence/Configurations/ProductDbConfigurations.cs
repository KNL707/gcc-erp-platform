using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

// NO HasQueryFilter() anywhere in this file — SalesDbContext has zero global
// query filters by design (documented crash history). TenantId/BusinessUnitId
// are filtered explicitly per-query in the repository layer.

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(SalesValueConverters.ProductIdConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(SalesValueConverters.TenantIdConverter);
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });
        
        builder.Property(x => x.ProductCategoryId)
            .HasConversion(SalesValueConverters.NullableProductCategoryIdConverter);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(255);
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.IsBundle).IsRequired().HasDefaultValue(false);
        builder.Property(x => x.ProductCode).HasMaxLength(100);

        // Decision: Products are BU-linked — product code is unique PER BU,
        // not tenant-wide. Two BUs in the same tenant may reuse a code.
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId, x.ProductCode })
            .IsUnique()
            .HasFilter("[ProductCode] IS NOT NULL");

        builder.Property(x => x.PictureAssetId);

        builder.Property(x => x.ProductFamilyId)
            .HasConversion(SalesValueConverters.NullableProductFamilyIdConverter);
        builder.Property(x => x.HardwareTypeId)
            .HasConversion(SalesValueConverters.NullableHardwareTypeIdConverter);
        builder.Property(x => x.CpuSpecificationId)
            .HasConversion(SalesValueConverters.NullableCpuSpecificationIdConverter);
        builder.Property(x => x.RegionId)
            .HasConversion(SalesValueConverters.NullableRegionIdConverter);
        
        builder.Property(x => x.UnitOfMeasureId)
            .HasConversion(SalesValueConverters.NullableUnitOfMeasureIdConverter);

        builder.Property(x => x.CurrencyCode)
            .IsRequired()
            .HasConversion(SalesValueConverters.CurrencyCodeConverter)
            .HasMaxLength(3);

        // ── Quantity Controls ──────────────────────────────────────────
        builder.Property(x => x.IsQuantityEditable).IsRequired();
        builder.Property(x => x.QuantityScale).IsRequired();
        builder.Property(x => x.DefaultQuantity).IsRequired().HasPrecision(18, 4);
        builder.Property(x => x.BatchQuantity).HasPrecision(18, 4);

        // ── Pricing Configuration ──────────────────────────────────────
        // FIXED (rule 5.19): HasConversion<string>() shorthand replaced with
        // explicit named converters — the shorthand form uses Convert.ChangeType
        // internally, which throws IConvertible on enums. This was the
        // confirmed root cause of the /api/sales/products 500 crash.
        builder.Property(x => x.PricingMethod)
            .IsRequired()
            .HasConversion(SalesValueConverters.PricingMethodConverter)
            .HasMaxLength(30);

        builder.Property(x => x.IsPricingMethodEditable).IsRequired();
        builder.Property(x => x.IsPriceEditable).IsRequired();

        builder.Property(x => x.SubscriptionPricingType)
            .HasConversion(SalesValueConverters.SubscriptionPricingTypeConverter)
            .HasMaxLength(20);

        builder.Property(x => x.SubscriptionTermMonths);

        builder.Property(x => x.DefaultPricingTableId)
            .HasConversion(SalesValueConverters.NullablePricingTableIdConverter);

        builder.Property(x => x.BlockPricingDimension)
            .IsRequired()
            .HasConversion(SalesValueConverters.BlockPricingDimensionConverter)
            .HasMaxLength(30);

        builder.Property(x => x.IsCostEditable).IsRequired();

        builder.Property(x => x.CostScheduleId)
            .HasConversion(SalesValueConverters.NullableCostScheduleIdConverter);

        builder.Property(x => x.IsOptional).IsRequired();
        builder.Property(x => x.IsPriceHiddenInSearch).IsRequired();
        builder.Property(x => x.PercentOfTotalRate).HasPrecision(18, 6);

        builder.Property(x => x.PercentOfTotalBase)
            .HasConversion(SalesValueConverters.PercentOfTotalBaseConverter)
            .HasMaxLength(20);

        builder.Property(x => x.PercentOfTotalCategory).HasMaxLength(100);
        builder.Property(x => x.PercentOfTotalConstraint).HasMaxLength(500);

        builder.Property(x => x.PercentOfTotalTargetId)
            .HasConversion(SalesValueConverters.NullableProductIdConverter);

        builder.Property(x => x.IsIncludedInPercentOfTotal).IsRequired();
        builder.Property(x => x.ExcludedFromPercentOfTotalCategory).HasMaxLength(100);

        // ── Discounting Configuration ──────────────────────────────────
        builder.Property(x => x.IsNonDiscountable).IsRequired();
        builder.Property(x => x.IsNonPartnerDiscountable).IsRequired();

        builder.Property(x => x.DiscountScheduleId)
            .HasConversion(SalesValueConverters.NullableDiscountScheduleIdConverter);

        builder.Property(x => x.DiscountCategory).HasMaxLength(100);

        builder.Property(x => x.TermDiscountScheduleId)
            .HasConversion(SalesValueConverters.NullableDiscountScheduleIdConverter);

        builder.Property(x => x.CompoundDiscountRate).HasPrecision(18, 6);

        builder.Property(x => x.TermDiscountLevel)
            .HasConversion(SalesValueConverters.TermDiscountLevelConverter)
            .HasMaxLength(20);

        // ── Workflow & Billing Configuration ────────────────────────────
        builder.Property(x => x.IsExcludedFromOpportunity).IsRequired();
        builder.Property(x => x.IsHidden).IsRequired();
        builder.Property(x => x.GeneratesContractedPrice).IsRequired();

        builder.Property(x => x.AssetConversionBehavior)
            .IsRequired()
            .HasConversion(SalesValueConverters.AssetConversionBehaviorConverter)
            .HasMaxLength(30);

        builder.Property(x => x.AssetAmendmentBehavior)
            .HasConversion(SalesValueConverters.AssetAmendmentBehaviorConverter)
            .HasMaxLength(20);

        builder.Property(x => x.SubscriptionType)
            .IsRequired()
            .HasConversion(SalesValueConverters.SubscriptionTypeConverter)
            .HasMaxLength(20);

        builder.Property(x => x.ChargeType)
            .IsRequired()
            .HasConversion(SalesValueConverters.ChargeTypeConverter)
            .HasMaxLength(20);

        builder.Property(x => x.IsTaxable).IsRequired();

        builder.Property(x => x.BillingType)
            .HasConversion(SalesValueConverters.BillingTypeConverter)
            .HasMaxLength(20);

        builder.Property(x => x.TaxCode).HasMaxLength(50);

        // ── Catalog display + audit (Session 1 follow-up) ──────────────
        builder.Property(x => x.UnitOfMeasure).IsRequired().HasMaxLength(50).HasDefaultValue("Each");
        builder.Property(x => x.WarrantyMonths);
        builder.Property(x => x.Version).IsRequired().HasDefaultValue(1);
        builder.Property(x => x.CreatedByUserId).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired().HasDefaultValueSql("SYSDATETIMEOFFSET()");
        builder.Property(x => x.LastModifiedByUserId);
        builder.Property(x => x.LastModifiedAt);
        
        // ── Relationships: each declared ONCE, from the owner (Product) side.
        // No HasOne<Product>() in the child configs — that duplicate pattern
        // caused phantom FK columns in Sprint 12 (rule 5.19).
        builder.HasMany(x => x.Attributes)
            .WithOne()
            .HasForeignKey("ProductId")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Attributes).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(x => x.CostTiers)
            .WithOne()
            .HasForeignKey("ProductId")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.CostTiers).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(x => x.DomainEvents);
        builder.Property(x => x.IsBundle).IsRequired().HasDefaultValue(false);
    }
}

public sealed class ProductAttributeConfiguration : IEntityTypeConfiguration<ProductAttribute>
{
    public void Configure(EntityTypeBuilder<ProductAttribute> builder)
    {
        builder.ToTable("ProductAttributes");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(SalesValueConverters.ProductAttributeIdConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.ProductId)
            .IsRequired()
            .HasConversion(SalesValueConverters.ProductIdConverter);
        builder.HasIndex(x => x.ProductId);

        builder.Property(x => x.AttributeName).IsRequired().HasMaxLength(150);

        // FIXED (rule 5.19): was HasConversion<string>() shorthand.
        builder.Property(x => x.AttributeType)
            .IsRequired()
            .HasConversion(SalesValueConverters.ProductAttributeTypeConverter)
            .HasMaxLength(20);

        builder.Property(x => x.AttributeValue).HasMaxLength(500);
        builder.Property(x => x.IsPricingDimension).IsRequired();
        builder.Property(x => x.SortOrder).IsRequired();
        builder.Property(x => x.IsRequired).IsRequired();
        builder.Property(x => x.DefaultValue).HasMaxLength(500);
        builder.Property(x => x.AllowedValues).HasColumnType("nvarchar(max)");

        // NO HasOne<Product>().WithMany() here — declared once, from
        // ProductConfiguration.
    }
}

public sealed class ProductCostConfiguration : IEntityTypeConfiguration<ProductCost>
{
    public void Configure(EntityTypeBuilder<ProductCost> builder)
    {
        builder.ToTable("ProductCosts");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(SalesValueConverters.ProductCostIdConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.ProductId)
            .IsRequired()
            .HasConversion(SalesValueConverters.ProductIdConverter);
        builder.HasIndex(x => x.ProductId);

        builder.Property(x => x.MinQuantity).IsRequired().HasPrecision(18, 4);
        builder.Property(x => x.MaxQuantity).HasPrecision(18, 4);
        builder.Property(x => x.UnitCost).IsRequired().HasPrecision(18, 4);
        builder.Property(x => x.EffectiveFrom);
        builder.Property(x => x.EffectiveTo);
        builder.Property(x => x.SortOrder).IsRequired();

        // NO HasOne<Product>().WithMany() here — declared once, from
        // ProductConfiguration.
    }
}

public sealed class ProductFamilyConfiguration : IEntityTypeConfiguration<ProductFamily>
{
    public void Configure(EntityTypeBuilder<ProductFamily> builder)
    {
        builder.ToTable("ProductFamilies");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(SalesValueConverters.ProductFamilyIdConverter)
            .ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(SalesValueConverters.TenantIdConverter);

        // No BusinessUnitId — confirmed tenant-global.
        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();

        builder.Property(x => x.Name).IsRequired().HasMaxLength(150);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.SortOrder).IsRequired();

        builder.Ignore(x => x.DomainEvents);
    }
}
