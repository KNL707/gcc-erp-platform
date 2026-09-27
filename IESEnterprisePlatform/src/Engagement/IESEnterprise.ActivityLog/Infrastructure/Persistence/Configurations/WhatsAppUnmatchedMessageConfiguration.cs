using IESEnterprise.ActivityLog.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

namespace IESEnterprise.ActivityLog.Infrastructure.Persistence.Configurations;

public sealed class WhatsAppUnmatchedMessageConfiguration : IEntityTypeConfiguration<WhatsAppUnmatchedMessage>
{
    public void Configure(EntityTypeBuilder<WhatsAppUnmatchedMessage> builder)
    {
        builder.ToTable("WhatsAppUnmatchedMessages");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new WhatsAppUnmatchedMessageId(v))
            .HasColumnName("Id");

        builder.Property(x => x.TenantId)
            .HasConversion(id => id.Value, v => new TenantId(v))
            .HasColumnName("TenantId")
            .IsRequired();

        builder.Property(x => x.FromNumber).HasMaxLength(30).IsRequired();
        builder.Property(x => x.MessageBody).HasMaxLength(4000);
        builder.Property(x => x.ProviderMessageId).HasMaxLength(100).IsRequired();

        builder.Property(x => x.Reason).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.IsResolved).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.IsDismissed).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.CandidateCount).IsRequired();
        builder.Property(x => x.ReceivedAt).IsRequired();

        builder.Property(x => x.ResolvedRelatedEntityType).HasMaxLength(30);
        builder.Property(x => x.ResolvedRelatedEntityId);
        builder.Property(x => x.ResolvedBusinessUnitId);
        builder.Property(x => x.ResolvedByUserId);
        builder.Property(x => x.ResolvedAt);

        // Powers "pending review queue for tenant X" — the query GetPendingAsync runs.
        builder.HasIndex(x => new { x.TenantId, x.IsResolved, x.IsDismissed })
            .HasDatabaseName("IX_WhatsAppUnmatchedMessages_Tenant_Status");
    }
}