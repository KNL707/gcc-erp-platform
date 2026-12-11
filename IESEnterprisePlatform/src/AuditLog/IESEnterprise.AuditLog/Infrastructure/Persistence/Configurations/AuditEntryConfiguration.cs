using IESEnterprise.AuditLog.Domain.Aggregates;
using IESEnterprise.AuditLog.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.AuditLog.Infrastructure.Persistence.Configurations;

internal static class AuditLogValueConverters
{
    public static readonly ValueConverter<AuditEntryId, Guid> AuditEntryIdConverter =
        new(id => id.Value, v => new AuditEntryId(v));

    public static readonly ValueConverter<TenantId, Guid> TenantIdConverter =
        new(id => id.Value, v => new TenantId(v));
}

public sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("AuditEntries");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(AuditLogValueConverters.AuditEntryIdConverter)
            .HasColumnName("AuditEntryId");

        builder.Property(x => x.TenantId)
            .HasConversion(AuditLogValueConverters.TenantIdConverter)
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

        builder.Property(x => x.ChangeOrigin).HasMaxLength(32);
        builder.Property(x => x.AiCorrelationId);
        builder.Property(x => x.ParentCorrelationId);
        builder.Property(x => x.Path).HasMaxLength(16);
        builder.Property(x => x.Feature).HasMaxLength(100);
        builder.Property(x => x.RequestedByUserId);
        builder.Property(x => x.ApprovedByUserId);

        builder.HasIndex(x => new { x.TenantId, x.OccurredAt })
            .HasDatabaseName("IX_AuditEntries_Tenant_OccurredAt");

        builder.HasIndex(x => new { x.TenantId, x.AiCorrelationId })
            .HasDatabaseName("IX_AuditEntries_Tenant_AiCorrelationId");

        builder.HasIndex(x => new { x.TenantId, x.ActorUserId })
            .HasDatabaseName("IX_AuditEntries_Tenant_ActorUserId");

        builder.HasIndex(x => new
            {
                x.TenantId,
                x.AiCorrelationId,
                x.EntityType,
                x.EntityId,
                x.Action
            })
            .IsUnique()
            .HasFilter("[AiCorrelationId] IS NOT NULL")
            .HasDatabaseName("UX_AuditEntries_Provenance");
    }
}
