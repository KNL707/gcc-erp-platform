using IESEnterprise.SalesManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

internal sealed class SalesOutboxMessageConfiguration : IEntityTypeConfiguration<SalesOutboxMessage>
{
    public void Configure(EntityTypeBuilder<SalesOutboxMessage> builder)
    {
        builder.ToTable("SalesOutboxMessages");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(
                new ValueConverter<SalesOutboxMessageId, Guid>(
                    id => id.Value,
                    v => new SalesOutboxMessageId(v)));

        builder.Property(x => x.TenantId).IsRequired();
        builder.Property(x => x.EventType).IsRequired().HasMaxLength(512);
        builder.Property(x => x.PayloadJson).IsRequired();
        builder.Property(x => x.OccurredAt).IsRequired();
        builder.Property(x => x.ProcessedAt);
        builder.Property(x => x.AttemptCount).IsRequired();
        builder.Property(x => x.LastError).HasMaxLength(2000);

        // Poller: WHERE ProcessedAt IS NULL ORDER BY OccurredAt
        builder.HasIndex(x => new { x.ProcessedAt, x.OccurredAt });
        builder.HasIndex(x => x.TenantId);
    }
}
