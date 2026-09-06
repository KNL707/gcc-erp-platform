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
        // real FK, since it spans four possible target tables (rule 5.45).
        builder.Property(x => x.RelatedEntityType).HasConversion<string>().HasMaxLength(20).IsRequired();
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
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.CompletedAt);
        builder.Property(x => x.IsDeleted).IsRequired();

        // WA-3 — WhatsAppMessage-only columns, all nullable (rule 5.24).
        builder.Property(x => x.WhatsAppNumber).HasMaxLength(20);
        builder.Property(x => x.Direction).HasConversion<string>().HasMaxLength(10);
        builder.Property(x => x.ProviderMessageId).HasMaxLength(100);
        builder.Property(x => x.DeliveryStatus).HasConversion<string>().HasMaxLength(20);

        // Most important index — powers the per-entity timeline query.
        // Verify this actually appears in the migration's Up() before
        // running `dotnet ef database update`.
        builder.HasIndex(x => new { x.RelatedEntityType, x.RelatedEntityId })
            .HasDatabaseName("IX_Activities_RelatedEntity");

        // Second most important — powers "My Open Tasks" (ACT-6).
        builder.HasIndex(x => new { x.AssignedToUserId, x.Status })
            .HasDatabaseName("IX_Activities_AssignedTo_Status");

        builder.HasIndex(x => x.TenantId)
            .HasDatabaseName("IX_Activities_TenantId");

        // WA-3 — powers the webhook receiver's lookup-by-message-ID when a
        // delivery-status callback arrives. Filtered because only
        // WhatsAppMessage rows populate this column — an unfiltered index
        // over mostly-NULL values wastes space and gives the optimizer a
        // worse selectivity estimate for no benefit. Verify this filter
        // syntax survives the migration generation step — SQL Server
        // filtered indexes are expressed via a raw T-SQL predicate string,
        // not a LINQ-translatable expression, and this project has hit
        // EF-generates-something-subtly-wrong surprises on less exotic
        // index shapes before (rule 5.13's empty-migration variant).
        builder.HasIndex(x => x.ProviderMessageId)
            .HasDatabaseName("IX_Activities_ProviderMessageId")
            .HasFilter("[ProviderMessageId] IS NOT NULL");

        // Soft-delete filter. Tenant isolation itself is NOT enforced here —
        // this codebase scopes tenants via dedicated connection (Isolated tier)
        // or SQL Server RLS (Standard/Pool tier), not an EF global query filter,
        // consistent with CrmDbContext's factory carrying no ITenantContext.
        // If this needs RLS in the Pool tier eventually, see rule R.7/§1.5 —
        // that is explicitly out of scope for this session.
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}