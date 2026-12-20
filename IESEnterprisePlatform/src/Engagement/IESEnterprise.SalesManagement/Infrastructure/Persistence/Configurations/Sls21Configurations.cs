using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

internal sealed class ExchangeRateConfiguration : IEntityTypeConfiguration<ExchangeRate>
{
    public void Configure(EntityTypeBuilder<ExchangeRate> builder)
    {
        builder.ToTable("ExchangeRates");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.TenantId).IsRequired().HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);
        builder.Property(x => x.FromCurrency).IsRequired().HasMaxLength(3);
        builder.Property(x => x.ToCurrency).IsRequired().HasMaxLength(3);
        builder.Property(x => x.Rate).HasPrecision(18, 8);
        builder.Property(x => x.EffectiveDate).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.FromCurrency, x.ToCurrency, x.EffectiveDate });
        builder.Property(x => x.CreatedAt).IsRequired();
    }
}

internal sealed class StageProbabilitySettingConfiguration : IEntityTypeConfiguration<StageProbabilitySetting>
{
    public void Configure(EntityTypeBuilder<StageProbabilitySetting> builder)
    {
        builder.ToTable("StageProbabilitySettings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.TenantId).IsRequired().HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);
        builder.Property(x => x.BusinessUnitId);
        builder.Property(x => x.StageName).IsRequired().HasMaxLength(50);
        builder.Property(x => x.Probability).HasPrecision(9, 4);
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId, x.StageName }).IsUnique();
        builder.Property(x => x.UpdatedAt).IsRequired();
    }
}

internal sealed class TenantFiscalSettingsConfiguration : IEntityTypeConfiguration<TenantFiscalSettings>
{
    public void Configure(EntityTypeBuilder<TenantFiscalSettings> builder)
    {
        builder.ToTable("TenantFiscalSettings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.TenantId).IsRequired().HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId).IsUnique();
        builder.Property(x => x.FiscalYearStartMonth).IsRequired();
        builder.Property(x => x.ReportingCurrency).IsRequired().HasMaxLength(3);
        builder.Property(x => x.UpdatedAt).IsRequired();
    }
}

internal sealed class SalesQuotaPlanConfiguration : IEntityTypeConfiguration<SalesQuotaPlan>
{
    public void Configure(EntityTypeBuilder<SalesQuotaPlan> builder)
    {
        builder.ToTable("SalesQuotaPlans");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.TenantId).IsRequired().HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
        builder.Property(x => x.PeriodStart).IsRequired();
        builder.Property(x => x.PeriodEnd).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();
    }
}

internal sealed class QuotaAllocationConfiguration : IEntityTypeConfiguration<QuotaAllocation>
{
    public void Configure(EntityTypeBuilder<QuotaAllocation> builder)
    {
        builder.ToTable("QuotaAllocations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.TenantId).IsRequired().HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => new { x.TenantId, x.QuotaPlanId });
        builder.Property(x => x.Amount).HasPrecision(18, 4);
    }
}

internal sealed class SalesForecastConfiguration : IEntityTypeConfiguration<SalesForecast>
{
    public void Configure(EntityTypeBuilder<SalesForecast> builder)
    {
        builder.ToTable("SalesForecasts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.TenantId).IsRequired().HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId, x.PeriodStart });
        builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
        builder.Property(x => x.PipelineAmount).HasPrecision(18, 4);
        builder.Property(x => x.BestCaseAmount).HasPrecision(18, 4);
        builder.Property(x => x.CommittedAmount).HasPrecision(18, 4);
        builder.Property(x => x.ClosedWonAmount).HasPrecision(18, 4);
        builder.Property(x => x.GeneratedAt).IsRequired();
    }
}

internal sealed class ForecastAdjustmentConfiguration : IEntityTypeConfiguration<ForecastAdjustment>
{
    public void Configure(EntityTypeBuilder<ForecastAdjustment> builder)
    {
        builder.ToTable("ForecastAdjustments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.TenantId).IsRequired().HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => new { x.TenantId, x.ForecastId });
        builder.Property(x => x.Bucket).IsRequired().HasMaxLength(20);
        builder.Property(x => x.DeltaAmount).HasPrecision(18, 4);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Property(x => x.CreatedAt).IsRequired();
    }
}
