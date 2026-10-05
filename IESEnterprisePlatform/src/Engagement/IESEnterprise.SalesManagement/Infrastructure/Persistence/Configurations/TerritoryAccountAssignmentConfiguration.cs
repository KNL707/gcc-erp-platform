using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

/// <summary>FC-5 — TerritoryAccountAssignments table (sales schema).</summary>
internal sealed class TerritoryAccountAssignmentConfiguration
    : IEntityTypeConfiguration<TerritoryAccountAssignment>
{
    public void Configure(EntityTypeBuilder<TerritoryAccountAssignment> builder)
    {
        builder.ToTable("TerritoryAccountAssignments");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new TerritoryAccountAssignmentId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(SalesValueConverters.TenantIdConverter);

        builder.Property(x => x.TerritoryId).IsRequired();
        builder.Property(x => x.AccountId).IsRequired();
        builder.Property(x => x.EffectiveFrom).IsRequired();
        builder.Property(x => x.EffectiveTo);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.Property(x => x.UpdatedByUserId);

        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => new { x.TenantId, x.AccountId, x.EffectiveFrom });
        builder.HasIndex(x => new { x.TenantId, x.TerritoryId });
    }
}
