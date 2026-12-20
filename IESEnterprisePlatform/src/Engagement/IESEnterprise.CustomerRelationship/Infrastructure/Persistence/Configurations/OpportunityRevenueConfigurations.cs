using IESEnterprise.CustomerRelationship.Domain.Aggregates;
using IESEnterprise.CustomerRelationship.Domain.ValueObjects;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Configurations;

internal sealed class OpportunityLineConfiguration : IEntityTypeConfiguration<OpportunityLine>
{
    public void Configure(EntityTypeBuilder<OpportunityLine> builder)
    {
        builder.ToTable("OpportunityLines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.OpportunityId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new OpportunityId(v));
        builder.HasIndex(x => new { x.TenantId, x.OpportunityId });

        builder.Property(x => x.Description).IsRequired().HasMaxLength(500);
        builder.Property(x => x.Quantity).HasPrecision(18, 4);
        builder.Property(x => x.UnitPrice).HasPrecision(18, 4);
        builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
        builder.Property(x => x.ProductId);
        builder.Property(x => x.SortOrder).IsRequired();
        builder.Ignore(x => x.LineTotal);
    }
}

internal sealed class OpportunityRevenueSplitConfiguration : IEntityTypeConfiguration<OpportunityRevenueSplit>
{
    public void Configure(EntityTypeBuilder<OpportunityRevenueSplit> builder)
    {
        builder.ToTable("OpportunityRevenueSplits");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.OpportunityId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new OpportunityId(v));
        builder.HasIndex(x => new { x.TenantId, x.OpportunityId });

        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.UserDisplayName).HasMaxLength(200);
        builder.Property(x => x.PercentShare).HasPrecision(9, 4);
        builder.HasIndex(x => new { x.TenantId, x.OpportunityId, x.UserId }).IsUnique();
    }
}

internal sealed class OpportunityRevenueScheduleEntryConfiguration
    : IEntityTypeConfiguration<OpportunityRevenueScheduleEntry>
{
    public void Configure(EntityTypeBuilder<OpportunityRevenueScheduleEntry> builder)
    {
        builder.ToTable("OpportunityRevenueSchedule");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.OpportunityId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new OpportunityId(v));
        builder.HasIndex(x => new { x.TenantId, x.OpportunityId, x.ScheduleDate });

        builder.Property(x => x.OpportunityLineId);
        builder.Property(x => x.ScheduleDate).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(18, 4);
        builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
        builder.Property(x => x.Notes).HasMaxLength(500);
    }
}
