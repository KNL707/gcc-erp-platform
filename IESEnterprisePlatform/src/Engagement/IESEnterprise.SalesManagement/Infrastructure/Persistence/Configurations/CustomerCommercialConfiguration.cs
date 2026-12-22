using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Entities;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

internal static class CommercialValueConverters
{
    public static readonly ValueConverter<RiskCategory, string> RiskCategory =
        new(v => v.ToString(), v => Enum.Parse<RiskCategory>(v));
    public static readonly ValueConverter<FreightTerms?, string?> FreightTerms =
        new(v => v.HasValue ? v.Value.ToString() : null,
            v => string.IsNullOrEmpty(v) ? null : Enum.Parse<FreightTerms>(v));
    public static readonly ValueConverter<Incoterm2020?, string?> Incoterm =
        new(v => v.HasValue ? v.Value.ToString() : null,
            v => string.IsNullOrEmpty(v) ? null : Enum.Parse<Incoterm2020>(v));
    public static readonly ValueConverter<InvoiceDeliveryMethod?, string?> InvoiceDelivery =
        new(v => v.HasValue ? v.Value.ToString() : null,
            v => string.IsNullOrEmpty(v) ? null : Enum.Parse<InvoiceDeliveryMethod>(v));
}

internal sealed class CustomerCommercialConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.Property(x => x.CreditHold).IsRequired().HasDefaultValue(false);
        builder.Property(x => x.CreditHoldReason).HasMaxLength(500);
        builder.Property(x => x.CreditHoldPlacedByUserId);
        builder.Property(x => x.CreditHoldPlacedAt);

        builder.Property(x => x.CreditClassCode).HasMaxLength(40);
        builder.Property(x => x.RiskCategory)
            .HasConversion(CommercialValueConverters.RiskCategory)
            .HasMaxLength(20)
            .HasDefaultValue(RiskCategory.Unknown);
        builder.Property(x => x.RiskReason).HasMaxLength(500);
        builder.Property(x => x.OverLimitTolerancePercent).HasPrecision(9, 4);

        builder.Property(x => x.DefaultPaymentTermId);
        builder.Property(x => x.DefaultPriceBookId);
        builder.Property(x => x.FreightTerms)
            .HasConversion(CommercialValueConverters.FreightTerms)
            .HasMaxLength(20);
        builder.Property(x => x.Incoterm)
            .HasConversion(CommercialValueConverters.Incoterm)
            .HasMaxLength(10);
        builder.Property(x => x.IncotermPlace).HasMaxLength(200);
        builder.Property(x => x.AllowPartialShipment).IsRequired().HasDefaultValue(false);
        builder.Property(x => x.InvoiceDeliveryMethod)
            .HasConversion(CommercialValueConverters.InvoiceDelivery)
            .HasMaxLength(20);
        builder.Property(x => x.SalesChannelCode).HasMaxLength(40);
    }
}

internal sealed class CustomerCreditLimitHistoryConfiguration
    : IEntityTypeConfiguration<CustomerCreditLimitHistory>
{
    public void Configure(EntityTypeBuilder<CustomerCreditLimitHistory> builder)
    {
        builder.ToTable("CustomerCreditLimitHistory");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.Property(x => x.CustomerId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new CustomerId(v));

        builder.Property(x => x.PreviousLimit).HasPrecision(18, 4);
        builder.Property(x => x.NewLimit).HasPrecision(18, 4);
        builder.Property(x => x.OverLimitTolerancePercent).HasPrecision(9, 4);
        builder.Property(x => x.ChangedByUserId).IsRequired();
        builder.Property(x => x.ApprovedByUserId);
        builder.Property(x => x.ChangeReason).HasMaxLength(500);
        builder.Property(x => x.EffectiveFrom).IsRequired();
        builder.Property(x => x.EffectiveTo);

        builder.HasIndex(x => new { x.TenantId, x.CustomerId })
            .HasDatabaseName("IX_CustomerCreditLimitHistory_Tenant_Customer");
    }
}
