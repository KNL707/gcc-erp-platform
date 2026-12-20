using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

internal sealed class TerritoryAssignmentRuleConfiguration : IEntityTypeConfiguration<TerritoryAssignmentRule>
{
    public void Configure(EntityTypeBuilder<TerritoryAssignmentRule> builder)
    {
        builder.ToTable("TerritoryAssignmentRules");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new TerritoryAssignmentRuleId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId, x.Priority });

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Priority).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.MatchCountry).HasMaxLength(100);
        builder.Property(x => x.MatchCity).HasMaxLength(100);
        builder.Property(x => x.MatchCompanyContains).HasMaxLength(200);
        builder.Property(x => x.TargetSalesTerritoryId).IsRequired();
        builder.Property(x => x.DefaultOwnerUserId);
        builder.Property(x => x.CreatedAt).IsRequired();
    }
}
