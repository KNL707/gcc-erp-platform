using IESEnterprise.SalesManagement.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

/// <summary>
/// Header-only EF mapping for ADR-022 Quote currency fields (SLS-03).
/// Do NOT call OwnsMany here — QuoteConfiguration already owns Lines.
/// Add TaxRate/TaxAmount HasPrecision inside QuoteConfiguration.OwnsMany locally (see docs).
/// </summary>
internal sealed class QuoteCurrencyAndTaxConfiguration : IEntityTypeConfiguration<Quote>
{
    public void Configure(EntityTypeBuilder<Quote> builder)
    {
        builder.Property(x => x.BaseCurrencyCode).HasMaxLength(3);
        builder.Property(x => x.ExchangeRate).HasPrecision(18, 8);
    }
}
