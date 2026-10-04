using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

/// <summary>FC-4 — TenantReportingCurrencies table (sales schema). One row per tenant.</summary>
internal sealed class TenantReportingCurrencyConfiguration : IEntityTypeConfiguration<TenantReportingCurrency>
{
    public void Configure(EntityTypeBuilder<TenantReportingCurrency> builder)
    {
        builder.ToTable("TenantReportingCurrencies");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new TenantReportingCurrencyId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(SalesValueConverters.TenantIdConverter);

        builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.Property(x => x.UpdatedByUserId);

        builder.HasIndex(x => x.TenantId).IsUnique();
    }
}
