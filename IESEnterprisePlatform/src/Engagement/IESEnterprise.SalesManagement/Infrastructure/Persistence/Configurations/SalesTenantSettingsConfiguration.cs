using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

internal sealed class SalesTenantSettingsConfiguration : IEntityTypeConfiguration<SalesTenantSettings>
{
    private static readonly ValueConverter<RiskCategory, string> RiskConverter =
        new(v => v.ToString(), v => Enum.Parse<RiskCategory>(v));
    private static readonly ValueConverter<VatTreatment, string> VatConverter =
        new(v => v.ToString(), v => Enum.Parse<VatTreatment>(v));
    private static readonly ValueConverter<FreightTerms?, string?> FreightConverter =
        new(v => v.HasValue ? v.Value.ToString() : null,
            v => string.IsNullOrEmpty(v) ? null : Enum.Parse<FreightTerms>(v));
    private static readonly ValueConverter<Incoterm2020?, string?> IncotermConverter =
        new(v => v.HasValue ? v.Value.ToString() : null,
            v => string.IsNullOrEmpty(v) ? null : Enum.Parse<Incoterm2020>(v));

    public void Configure(EntityTypeBuilder<SalesTenantSettings> builder)
    {
        builder.ToTable("SalesTenantSettings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId).IsUnique()
            .HasDatabaseName("UX_SalesTenantSettings_Tenant");

        builder.Property(x => x.DefaultCurrencyCode).IsRequired().HasMaxLength(3);
        builder.Property(x => x.DefaultPaymentTermId);
        builder.Property(x => x.DefaultPriceBookId);
        builder.Property(x => x.DefaultCreditClassCode).HasMaxLength(40);
        builder.Property(x => x.DefaultSalesChannelCode).HasMaxLength(40);
        builder.Property(x => x.DefaultRiskCategory).HasConversion(RiskConverter).HasMaxLength(20);
        builder.Property(x => x.DefaultOverLimitTolerancePercent).HasPrecision(9, 4);
        builder.Property(x => x.DefaultVatTreatment).HasConversion(VatConverter).HasMaxLength(30);
        builder.Property(x => x.AllowPartialShipmentDefault).IsRequired();
        builder.Property(x => x.DefaultFreightTerms).HasConversion(FreightConverter).HasMaxLength(20);
        builder.Property(x => x.DefaultIncoterm).HasConversion(IncotermConverter).HasMaxLength(10);
        builder.Property(x => x.CreditWarningPercent).HasPrecision(9, 4).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();
    }
}
