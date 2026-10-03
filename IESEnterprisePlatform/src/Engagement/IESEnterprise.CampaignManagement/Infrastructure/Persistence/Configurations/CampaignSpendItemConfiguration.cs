using IESEnterprise.CampaignManagement.Domain.Entities;
using IESEnterprise.CampaignManagement.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.CampaignManagement.Infrastructure.Persistence.Configurations;

internal sealed class CampaignSpendItemConfiguration : IEntityTypeConfiguration<CampaignSpendItem>
{
    public void Configure(EntityTypeBuilder<CampaignSpendItem> builder)
    {
        builder.ToTable("CampaignSpendItems");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(
                new ValueConverter<CampaignSpendItemId, Guid>(
                    id => id.Value,
                    v => new CampaignSpendItemId(v)));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(
                new ValueConverter<TenantId, Guid>(
                    id => id.Value,
                    v => new TenantId(v)));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.CampaignId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.CampaignId });
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId, x.Type });

        builder.Property(x => x.CampaignKind).IsRequired().HasMaxLength(20);

        builder.Property(x => x.Category)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(x => x.Type)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.Currency).IsRequired().HasMaxLength(10);
        builder.Property(x => x.Description).IsRequired().HasMaxLength(1000);
        builder.Property(x => x.ExternalReference).HasMaxLength(200);
        builder.Property(x => x.IncurredAt);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.CreatedByUserId);
        builder.Property(x => x.IsDeleted).IsRequired();
        builder.Property(x => x.DeletedAt);
    }
}
