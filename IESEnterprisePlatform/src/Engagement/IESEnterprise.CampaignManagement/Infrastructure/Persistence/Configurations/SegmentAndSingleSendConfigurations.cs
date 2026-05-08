using IESEnterprise.CampaignManagement.Domain.Aggregates;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Configurations;

internal sealed class CampaignSegmentConfiguration : IEntityTypeConfiguration<CampaignSegment>
{
    public void Configure(EntityTypeBuilder<CampaignSegment> builder)
    {
        builder.ToTable("CampaignSegments");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new CampaignSegmentId(v));

        builder.Property(x => x.TenantId)
            .HasConversion(id => id.Value, v => new Platform.SharedKernel.Domain.ValueObjects.TenantId(v))
            .IsRequired();

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.LastModifiedAt).IsRequired();

        // SegmentSource owned value object — flat columns
        builder.OwnsOne(x => x.Source, src =>
        {
            src.Property(s => s.SourceType)
                .HasColumnName("SourceType")
                .HasConversion<string>()
                .HasMaxLength(50)
                .IsRequired();

            src.Property(s => s.ExternalReferenceId)
                .HasColumnName("ExternalReferenceId")
                .IsRequired();
        });

        // Tenant data segregation index — all queries are always scoped by TenantId
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });
    }
}

internal sealed class SingleSendCampaignConfiguration : IEntityTypeConfiguration<SingleSendCampaign>
{
    public void Configure(EntityTypeBuilder<SingleSendCampaign> builder)
    {
        builder.ToTable("SingleSendCampaigns");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new SingleSendCampaignId(v));

        builder.Property(x => x.TenantId)
            .HasConversion(id => id.Value, v => new Platform.SharedKernel.Domain.ValueObjects.TenantId(v))
            .IsRequired();

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(300);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(x => x.IsAbTest).IsRequired();
        builder.Property(x => x.EmailTemplateId);        // nullable — null for A/B campaigns
        builder.Property(x => x.WinningVariantTemplateId); // nullable — set after winner selected
        builder.Property(x => x.ScheduledAt);
        builder.Property(x => x.SentAt);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.LastModifiedAt).IsRequired();

        builder.Property(x => x.SegmentId)
            .HasConversion(id => id.Value, v => new CampaignSegmentId(v))
            .IsRequired();

        // CampaignBudget — optional owned VO, stored as nullable flat columns
        builder.OwnsOne(x => x.Budget, b =>
        {
            b.Property(v => v.Amount).HasColumnName("BudgetAmount").HasColumnType("decimal(18,4)");
            b.Property(v => v.Currency).HasColumnName("BudgetCurrency").HasMaxLength(3);
        });

        // EmailVariant A — nullable owned VO
        builder.OwnsOne(x => x.VariantA, v =>
        {
            v.Property(e => e.EmailTemplateId).HasColumnName("VariantATemplateId");
            v.Property(e => e.SplitRatio).HasColumnName("VariantASplitRatio");
            v.Property(e => e.Label).HasColumnName("VariantALabel").HasMaxLength(100);
        });

        // EmailVariant B — nullable owned VO
        builder.OwnsOne(x => x.VariantB, v =>
        {
            v.Property(e => e.EmailTemplateId).HasColumnName("VariantBTemplateId");
            v.Property(e => e.SplitRatio).HasColumnName("VariantBSplitRatio");
            v.Property(e => e.Label).HasColumnName("VariantBLabel").HasMaxLength(100);
        });

        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });
        builder.HasIndex(x => new { x.TenantId, x.Status });
    }
}
