using IESEnterprise.ActivityLog.Domain.Aggregates;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.ActivityLog.Infrastructure.Persistence.Configurations;

public sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> builder)
    {
        builder.ToTable("Activities");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new ActivityId(v))
            .HasColumnName("ActivityId");

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));

        builder.Property(x => x.BusinessUnitId).IsRequired();

        // RelatedEntityId is a bare Guid + discriminator — deliberately NOT a
        // real FK, since it spans multiple possible target tables (rule 5.45).
        // SLS-24 extended RelatedEntityType with Customer/Quote/SalesOrder/SalesContract.
        builder.Property(x => x.RelatedEntityType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.RelatedEntityId).IsRequired();

        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(x => x.Subject).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(4000);

        builder.Property(x => x.DueAt);
        builder.Property(x => x.OccurredAt);
        builder.Property(x => x.Duration);

        builder.Property(x => x.AssignedToUserId).IsRequired();
        builder.Property(x => x.CreatedByUserId).IsRequired();
        builder.Property(x => x.CompletedAt);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.IsDeleted).IsRequired();

        // WA-3 — WhatsAppMessage-only columns, all nullable (rule 5.24).
        builder.Property(x => x.WhatsAppNumber).HasMaxLength(20);
        builder.Property(x => x.Direction).HasConversion<string>().HasMaxLength(10);
        builder.Property(x => x.ProviderMessageId).HasMaxLength(100);
        builder.Property(x => x.DeliveryStatus).HasConversion<string>().HasMaxLength(20);

        // SLS-24 — external sync metadata (nullable additive).
        builder.Property(x => x.ExternalSyncProvider).HasMaxLength(50);
        builder.Property(x => x.ExternalSyncId).HasMaxLength(200);
        builder.Property(x => x.ExternalSyncedAt);

        builder.HasIndex(x => new { x.RelatedEntityType, x.RelatedEntityId })
            .HasDatabaseName("IX_Activities_RelatedEntity");

        builder.HasIndex(x => new { x.AssignedToUserId, x.Status })
            .HasDatabaseName("IX_Activities_AssignedTo_Status");

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_Activities_TenantId");

        builder.HasIndex(x => x.ProviderMessageId)
            .HasDatabaseName("IX_Activities_ProviderMessageId")
            .HasFilter("[ProviderMessageId] IS NOT NULL");

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
