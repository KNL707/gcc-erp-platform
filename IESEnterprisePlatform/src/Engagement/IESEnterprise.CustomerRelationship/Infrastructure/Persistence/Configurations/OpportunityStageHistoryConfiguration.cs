using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Configurations;

public sealed class OpportunityStageHistoryConfiguration : IEntityTypeConfiguration<OpportunityStageHistory>
{
    public void Configure(EntityTypeBuilder<OpportunityStageHistory> builder)
    {
        builder.ToTable("OpportunityStageHistories");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new OpportunityStageHistoryId(v))
            .ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();

        builder.Property(x => x.OpportunityId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new OpportunityId(v));
        builder.HasIndex(x => x.OpportunityId);

        builder.Property(x => x.FromStage).IsRequired().HasMaxLength(50);
        builder.Property(x => x.ToStage).IsRequired().HasMaxLength(50);
        builder.Property(x => x.Reason).HasMaxLength(100);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.ChangedByUserId);
        builder.Property(x => x.ChangedByUserName).HasMaxLength(256);
        builder.Property(x => x.ChangedAt).IsRequired();
    }
}