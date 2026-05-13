using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using IESEnterprise.Platform.Provisioning.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core mapping for the Tenant aggregate.
/// Table: platform.Tenants
/// </summary>
internal sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    internal static readonly char[] separator = new[] { ',' };

    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("Tenants");

        // Primary key
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id)
            .HasConversion(
                id => id.Value,
                value => new TenantId(value))
            .HasColumnName("TenantId")
            .IsRequired();

        // Slug — unique, immutable
        builder.Property(t => t.Slug)
            .HasConversion(
                slug => slug.Value,
                value => new TenantSlug(value))
            .HasColumnName("Slug")
            .HasMaxLength(63)
            .IsRequired();

        builder.HasIndex(t => t.Slug)
            .IsUnique()
            .HasDatabaseName("UX_Tenants_Slug");

        // Scalar properties
        builder.Property(t => t.CompanyName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(t => t.OwnerEmail)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(t => t.Tier)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(t => t.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(t => t.DedicatedConnectionString)
            .HasMaxLength(1000)
            .IsRequired(false);

        builder.Property(t => t.ProvisionedAt)
            .IsRequired();

        builder.Property(t => t.LastModifiedAt)
            .IsRequired();

        // Template — stored as code string, rehydrated via TenantTemplate.FromCode()
        builder.Property<string>("TemplateCode")
            .HasColumnName("TemplateCode")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(t => t.EnabledModules) // Target your real property, NOT <string>("EnabledModulesRaw")
            .HasColumnName("EnabledModules")
            .HasMaxLength(2000)
            .IsRequired()
            .HasConversion(
                // 1. Convert collection to comma-separated string for SQL Server
                modules => string.Join(',', modules ?? Array.Empty<string>()), // Fixed typo here

                // 2. Convert comma-separated string from SQL Server back to a List/IReadOnlyList
                raw => (raw ?? string.Empty)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .ToList()
            );

        //builder.Ignore(t => t.EnabledModules);

        // Indexes
        builder.HasIndex(t => t.Status)
            .HasDatabaseName("IX_Tenants_Status");

        builder.HasIndex(t => t.Tier)
            .HasDatabaseName("IX_Tenants_Tier");
    }
}
