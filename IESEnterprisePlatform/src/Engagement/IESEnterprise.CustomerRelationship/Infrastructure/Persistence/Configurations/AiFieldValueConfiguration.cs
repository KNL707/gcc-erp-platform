using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Configurations;

public sealed class AiFieldValueConfiguration : IEntityTypeConfiguration<AiFieldValue>
{
    public void Configure(EntityTypeBuilder<AiFieldValue> builder)
    {
        builder.ToTable("AiFieldValues");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new AiFieldValueId(v))
            .ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.EntityType).IsRequired().HasMaxLength(50);
        builder.Property(x => x.EntityId).IsRequired();
        builder.Property(x => x.FieldKey).IsRequired().HasMaxLength(100);
        builder.Property(x => x.ValueJson).IsRequired().HasColumnType("nvarchar(max)");
        builder.Property(x => x.Confidence).HasPrecision(5, 4);
        builder.Property(x => x.ModelUsed).IsRequired().HasMaxLength(100);
        builder.Property(x => x.GeneratedAt).IsRequired();
        builder.Property(x => x.IsStale).IsRequired().HasDefaultValue(false);

        // Matches UQ_AiFieldValues_Entity_Field — UpsertAsync's raw SQL
        // MERGE relies on this existing.
        builder.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId, x.FieldKey })
            .IsUnique()
            .HasDatabaseName("UQ_AiFieldValues_Entity_Field");

        // No FK relationship declared — EntityType/EntityId are opaque by
        // design (see AiFieldValue.cs XML doc). Do not "clean this up" into
        // a real FK; that reintroduces the rigidity this table avoids.
    }
}