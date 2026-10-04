using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

/// <summary>FC-3 — StageProbabilityConfig table (sales schema).</summary>
internal sealed class StageProbabilityConfigConfiguration : IEntityTypeConfiguration<StageProbabilityConfig>
{
    public void Configure(EntityTypeBuilder<StageProbabilityConfig> builder)
    {
        builder.ToTable("StageProbabilityConfigs");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new StageProbabilityConfigId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(SalesValueConverters.TenantIdConverter);

        builder.Property(x => x.BusinessUnitId);
        builder.Property(x => x.Stage).IsRequired().HasMaxLength(50);
        builder.Property(x => x.ProbabilityPercent).IsRequired().HasPrecision(5, 2);
        builder.Property(x => x.IsApproved).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.Property(x => x.UpdatedByUserId);

        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId, x.Stage }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}
