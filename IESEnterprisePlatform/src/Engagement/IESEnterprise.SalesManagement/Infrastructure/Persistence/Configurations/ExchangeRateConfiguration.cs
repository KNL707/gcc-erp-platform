using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

/// <summary>FC-4 — ExchangeRates table (sales schema).</summary>
internal sealed class ExchangeRateConfiguration : IEntityTypeConfiguration<ExchangeRate>
{
    public void Configure(EntityTypeBuilder<ExchangeRate> builder)
    {
        builder.ToTable("ExchangeRates");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new ExchangeRateId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(SalesValueConverters.TenantIdConverter);

        builder.Property(x => x.FromCurrency).IsRequired().HasMaxLength(3);
        builder.Property(x => x.ToCurrency).IsRequired().HasMaxLength(3);
        builder.Property(x => x.Rate).IsRequired().HasPrecision(18, 8);
        builder.Property(x => x.EffectiveDate).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.Property(x => x.UpdatedByUserId);

        builder.HasIndex(x => new { x.TenantId, x.FromCurrency, x.ToCurrency, x.EffectiveDate }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}
