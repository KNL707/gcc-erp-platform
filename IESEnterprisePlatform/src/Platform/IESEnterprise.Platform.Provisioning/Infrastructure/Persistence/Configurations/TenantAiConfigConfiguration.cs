using IESEnterprise.Platform.Provisioning.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.Platform.Provisioning.Infrastructure.Persistence.Configurations;

/// <summary>
/// AI provider + P7 autonomy columns on Tenant (separate from TenantConfiguration).
/// </summary>
public sealed class TenantAiConfigConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.Property(x => x.PreferredAiProvider)
            .HasMaxLength(50)
            .IsRequired(false);

        builder.Property(x => x.AiEnabled)
            .IsRequired()
            .HasDefaultValue(true);

        // P7-01 — autonomy opt-in (default OFF)
        builder.Property(x => x.AutonomyEnabled)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.AutonomyAllowedActions)
            .HasMaxLength(500)
            .IsRequired(false);

    }
}
