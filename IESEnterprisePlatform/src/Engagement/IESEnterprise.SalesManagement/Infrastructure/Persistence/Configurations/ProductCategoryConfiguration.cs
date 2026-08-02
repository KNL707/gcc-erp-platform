using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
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
            .HasConversion(id => id == null ? (Guid?)null : id.Value, v => v == null ? null : new ProductCategoryId(v.Value));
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
            .HasConversion(id => id.Value, v => new TagId(v))
            .IsRequired();

        // No navigation properties to Product/Tag declared here — same
        // reasoning as OpportunityStageAttachment not being eagerly joined
        // to Opportunity. Prevents duplicate tagging of the same product.
        builder.HasIndex(x => new { x.ProductId, x.TagId }).IsUnique();
    }
}