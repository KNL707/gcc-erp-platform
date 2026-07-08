using IESEnterprise.AuditLog.Domain.Aggregates;
using IESEnterprise.AuditLog.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.AuditLog.Infrastructure.Persistence.Configurations;

public sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("AuditEntries");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new AuditEntryId(v))
            .HasColumnName("AuditEntryId");

        builder.Property(x => x.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .IsRequired();
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId);
        builder.Property(x => x.SourceContext).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Action).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ActorUserId).IsRequired();
        builder.Property(x => x.ActorDisplayName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.ActorEmail).HasMaxLength(320).IsRequired();
        builder.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityId).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityDescription).HasMaxLength(500).IsRequired();
        builder.Property(x => x.DetailsJson).HasColumnType("nvarchar(max)");
        builder.Property(x => x.OccurredAt).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.OccurredAt })
            .HasDatabaseName("IX_AuditEntries_Tenant_OccurredAt");
    }
}