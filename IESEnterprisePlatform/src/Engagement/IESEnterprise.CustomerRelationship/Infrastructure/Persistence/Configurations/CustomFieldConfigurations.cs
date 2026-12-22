using IESEnterprise.CustomerRelationship.Domain.Entities;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Configurations;

internal sealed class CustomFieldDefinitionConfiguration : IEntityTypeConfiguration<CustomFieldDefinition>
{
    private static readonly ValueConverter<CustomFieldDataType, string> TypeConv =
        new(v => v.ToString(), v => Enum.Parse<CustomFieldDataType>(v));

    public void Configure(EntityTypeBuilder<CustomFieldDefinition> builder)
    {
        builder.ToTable("CustomFieldDefinitions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.Property(x => x.EntityType).IsRequired().HasMaxLength(50);
        builder.Property(x => x.FieldKey).IsRequired().HasMaxLength(80);
        builder.Property(x => x.DisplayName).IsRequired().HasMaxLength(200);
        builder.Property(x => x.DataType).HasConversion(TypeConv).HasMaxLength(20).IsRequired();
        builder.Property(x => x.IsRequired).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.OptionsJson).HasMaxLength(4000);
        builder.Property(x => x.SortOrder).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.EntityType, x.FieldKey })
            .IsUnique()
            .HasDatabaseName("IX_CustomFieldDefinitions_Tenant_Entity_Key");
    }
}

internal sealed class CustomFieldValueConfiguration : IEntityTypeConfiguration<CustomFieldValue>
{
    public void Configure(EntityTypeBuilder<CustomFieldValue> builder)
    {
        builder.ToTable("CustomFieldValues");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.Property(x => x.EntityType).IsRequired().HasMaxLength(50);
        builder.Property(x => x.EntityId).IsRequired();
        builder.Property(x => x.FieldKey).IsRequired().HasMaxLength(80);
        builder.Property(x => x.ValueJson).IsRequired().HasMaxLength(4000);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.Property(x => x.UpdatedByUserId);

        builder.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId, x.FieldKey })
            .IsUnique()
            .HasDatabaseName("IX_CustomFieldValues_Entity_Key");
        builder.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId });
    }
}
