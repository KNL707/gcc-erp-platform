using IESEnterprise.AiOrchestration.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.AiOrchestration.Infrastructure.Persistence.Configurations;

public sealed class AiTelemetryEventConfiguration : IEntityTypeConfiguration<AiTelemetryEvent>
{
    public void Configure(EntityTypeBuilder<AiTelemetryEvent> builder)
    {
        builder.ToTable("AiTelemetryEvents");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.FeatureKey).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Provider).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Model).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Error).HasMaxLength(2000);
        builder.Property(x => x.FeedbackNotes).HasMaxLength(1000);
        builder.Property(x => x.AiCorrelationId);

        builder.HasIndex(x => new { x.TenantId, x.FeatureKey, x.OccurredAtUtc });
        builder.HasIndex(x => new { x.TenantId, x.Feedback });
        builder.HasIndex(x => x.OccurredAtUtc);
        builder.HasIndex(x => new { x.TenantId, x.AiCorrelationId })
            .HasFilter("[AiCorrelationId] IS NOT NULL");
    }
}
