using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

/// <summary>FC-5 — SalesQuotas table (sales schema).</summary>
internal sealed class SalesQuotaConfiguration : IEntityTypeConfiguration<SalesQuota>
{
    public void Configure(EntityTypeBuilder<SalesQuota> builder)
    {
        builder.ToTable("SalesQuotas");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new SalesQuotaId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(SalesValueConverters.TenantIdConverter);

        builder.Property(x => x.SubjectType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.SubjectId).IsRequired();
        builder.Property(x => x.PeriodType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.PeriodStart).IsRequired();
        builder.Property(x => x.Currency).IsRequired().HasMaxLength(3);
        builder.Property(x => x.Amount).IsRequired().HasPrecision(18, 2);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.Property(x => x.UpdatedByUserId);

        builder.HasIndex(x => new { x.TenantId, x.SubjectType, x.SubjectId, x.PeriodType, x.PeriodStart })
            .IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}
