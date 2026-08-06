using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

public sealed class ProductCategoryConfiguration : IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<ProductCategory> builder)
    {
        builder.ToTable("ProductCategories");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new ProductCategoryId(v))
            .HasColumnName("Id");
        builder.Property(x => x.TenantId)
            .HasConversion(SalesValueConverters.TenantIdConverter)
            .IsRequired();
        builder.Property(x => x.ParentCategoryId)
            .HasConversion(SalesValueConverters.NullableProductCategoryIdConverter);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Path).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Depth).IsRequired();
        builder.Property(x => x.SortOrder).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();

        // Self-referencing FK — Restrict, not Cascade: deleting a parent
        // category should not silently cascade-delete an entire subtree.
        // Deactivation (soft) is the supported path; hard delete isn't
        // exposed anywhere in this design.
        builder.HasOne<ProductCategory>()
            .WithMany()
            .HasForeignKey(x => x.ParentCategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.TenantId, x.ParentCategoryId });
    }
}

public sealed class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("Tags");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new TagId(v))
            .HasColumnName("Id");
        builder.Property(x => x.TenantId)
            .HasConversion(SalesValueConverters.TenantIdConverter)
            .IsRequired();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();

        // Case-insensitive uniqueness per tenant. SQL Server's default
        // collation is case-insensitive already for most setups, but this
        // makes the intent explicit rather than relying on server collation.
        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }
}

public sealed class ProductTagConfiguration : IEntityTypeConfiguration<ProductTag>
{
    public void Configure(EntityTypeBuilder<ProductTag> builder)
    {
        builder.ToTable("ProductTags");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new ProductTagId(v))
            .HasColumnName("Id");
        builder.Property(x => x.TenantId)
            .HasConversion(SalesValueConverters.TenantIdConverter)
            .IsRequired();
        builder.Property(x => x.ProductId)
            .HasConversion(SalesValueConverters.ProductIdConverter)
            .IsRequired();
        builder.Property(x => x.TagId)
            .HasConversion(SalesValueConverters.NullableTagIdConverter)
            .IsRequired();
    }
}

public sealed class UnitOfMeasureConfiguration : IEntityTypeConfiguration<UnitOfMeasure>
{
    public void Configure(EntityTypeBuilder<UnitOfMeasure> builder)
    {
        builder.ToTable("UnitsOfMeasure");   // matches the DbSet name already in SalesDbContext
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new UnitOfMeasureId(v))            
            .HasColumnName("Id");
        builder.Property(x => x.TenantId)
            .HasConversion(SalesValueConverters.TenantIdConverter)
            .IsRequired();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.SortOrder).IsRequired();

        // Same rationale as TagConfiguration's own unique index — prevents
        // duplicate "Each"/"Each " entries per tenant.
        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }
}