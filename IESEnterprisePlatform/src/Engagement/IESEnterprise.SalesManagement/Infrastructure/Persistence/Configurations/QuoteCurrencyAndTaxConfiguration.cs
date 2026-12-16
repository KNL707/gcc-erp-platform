using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

/// <summary>
/// Additive EF mapping for ADR-022 fields on Quote / QuoteLine (SLS-03).
/// Complements <see cref="QuoteConfiguration"/> without redefining OwnsMany.
/// </summary>
internal sealed class QuoteCurrencyAndTaxConfiguration : IEntityTypeConfiguration<Quote>
{
    private static readonly ValueConverter<VatCategory, string> VatCategoryConverter =
        new(v => v.ToString(), v => Enum.Parse<VatCategory>(v));

    private static readonly ValueConverter<TaxRoundingMethod, string> TaxRoundingConverter =
        new(v => v.ToString(), v => Enum.Parse<TaxRoundingMethod>(v));

    private static readonly ValueConverter<VatCategory?, string?> NullableVatCategoryConverter =
        new(v => v == null ? null : v.ToString(),
            v => v == null ? null : Enum.Parse<VatCategory>(v));

    private static readonly ValueConverter<TaxRoundingMethod?, string?> NullableTaxRoundingConverter =
        new(v => v == null ? null : v.ToString(),
            v => v == null ? null : Enum.Parse<TaxRoundingMethod>(v));

    public void Configure(EntityTypeBuilder<Quote> builder)
    {
        builder.Property(x => x.BaseCurrencyCode).HasMaxLength(3);
        builder.Property(x => x.ExchangeRate).HasPrecision(18, 8);

        // Owned lines already mapped in QuoteConfiguration — extend scalar tax columns via metadata.
        var lines = builder.Metadata.FindNavigation(nameof(Quote.Lines))?.TargetEntityType;
        if (lines is null) return;

        // Prefer property builders on the owned type when available at model finalization.
        // Migration Up() is authoritative for schema; these mappings keep EF aligned.
        builder.OwnsMany(x => x.Lines, line =>
        {
            line.Property(l => l.TaxRate).HasPrecision(9, 4);
            line.Property(l => l.TaxJurisdiction).HasMaxLength(100);
            line.Property(l => l.TaxVatCategory)
                .HasConversion(NullableVatCategoryConverter)
                .HasMaxLength(30);
            line.Property(l => l.TaxIsInclusive);
            line.Property(l => l.TaxRoundingMethod)
                .HasConversion(NullableTaxRoundingConverter)
                .HasMaxLength(30);
            line.Property(l => l.TaxAmount).HasPrecision(18, 4);
            line.Ignore(l => l.TaxSnapshot);
        });
    }
}
