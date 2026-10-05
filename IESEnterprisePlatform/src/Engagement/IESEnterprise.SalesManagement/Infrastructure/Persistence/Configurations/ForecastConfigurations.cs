using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

internal sealed class ForecastPeriodConfiguration : IEntityTypeConfiguration<ForecastPeriod>
{
    public void Configure(EntityTypeBuilder<ForecastPeriod> builder)
    {
        builder.ToTable("ForecastPeriods");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasConversion(id => id.Value, v => new ForecastPeriodId(v));
        builder.Property(x => x.TenantId).IsRequired().HasConversion(SalesValueConverters.TenantIdConverter);
        builder.Property(x => x.PeriodType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Start).IsRequired();
        builder.Property(x => x.End).IsRequired();
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.PeriodType, x.Start }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

internal sealed class ForecastSubmissionConfiguration : IEntityTypeConfiguration<ForecastSubmission>
{
    public void Configure(EntityTypeBuilder<ForecastSubmission> builder)
    {
        builder.ToTable("ForecastSubmissions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasConversion(id => id.Value, v => new ForecastSubmissionId(v));
        builder.Property(x => x.TenantId).IsRequired().HasConversion(SalesValueConverters.TenantIdConverter);
        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.Property(x => x.PeriodId).IsRequired();
        builder.Property(x => x.SubmittedByUserId).IsRequired();
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.SubmittedAt);
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.Property(x => x.NoCloseDateCount).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId, x.PeriodId, x.SubmittedByUserId }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

/// <summary>Own table — not owned collection (rule 5.35). Carries TenantId for RLS.</summary>
internal sealed class ForecastLineConfiguration : IEntityTypeConfiguration<ForecastLine>
{
    public void Configure(EntityTypeBuilder<ForecastLine> builder)
    {
        builder.ToTable("ForecastLines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasConversion(id => id.Value, v => new ForecastLineId(v));
        builder.Property(x => x.TenantId).IsRequired();
        builder.Property(x => x.SubmissionId).IsRequired();
        builder.Property(x => x.OpportunityId).IsRequired();
        builder.Property(x => x.Category).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.ManagerCategoryOverride).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.OverriddenByUserId);
        builder.Property(x => x.OverrideReason).HasMaxLength(500);
        builder.Property(x => x.StageAtSubmit).HasMaxLength(50);
        builder.Property(x => x.ProbabilityAtSubmit).HasPrecision(5, 2);
        builder.Property(x => x.ValueAtSubmit).HasPrecision(18, 2);
        builder.Property(x => x.CurrencyAtSubmit).HasMaxLength(3);
        builder.Property(x => x.ReportingAmountAtSubmit).HasPrecision(18, 2);
        builder.Property(x => x.FxRateUsed).HasPrecision(18, 8);
        builder.Property(x => x.FxRateDate);
        builder.Property(x => x.TerritoryIdAtSubmit);
        builder.Property(x => x.OwnerUserIdAtSubmit);
        builder.Property(x => x.ExpectedCloseDateAtSubmit);
        builder.Property(x => x.IsSnapshot).IsRequired();
        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => new { x.TenantId, x.SubmissionId });
        builder.HasIndex(x => new { x.SubmissionId, x.OpportunityId }).IsUnique();
    }
}
