using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;

// ── Value converters ──────────────────────────────────────────────────────────
// Rule 5.19: ALL converters must use the explicit ValueConverter<TModel,TProvider>
// form. Shorthand HasConversion<string>() generates Convert.ChangeType internally
// which crashes with IConvertible in EF Core 10 during query SQL generation.

internal static class SalesValueConverters
{
    public static readonly ValueConverter<QuoteStatus, string> QuoteStatusConverter =
        new ValueConverter<QuoteStatus, string>(
            v => v.ToString(),
            v => Enum.Parse<QuoteStatus>(v));

    public static readonly ValueConverter<TerritoryType, string> TerritoryTypeConverter =
        new ValueConverter<TerritoryType, string>(
            v => v.ToString(),
            v => Enum.Parse<TerritoryType>(v));
}

// ── SalesMethod ───────────────────────────────────────────────────────────────

internal sealed class SalesMethodConfiguration : IEntityTypeConfiguration<SalesMethod>
{
    public void Configure(EntityTypeBuilder<SalesMethod> builder)
    {
        builder.ToTable("SalesMethods");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new SalesMethodId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId)
            .IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.Description)
            .HasMaxLength(1000);

        builder.Property(x => x.IsActive)
            .IsRequired();

        builder.OwnsMany(x => x.Stages, stage =>
        {
            stage.ToTable("SalesStages");
            stage.WithOwner().HasForeignKey("SalesMethodId");

            stage.HasKey(s => s.Id);
            stage.Property(s => s.Id).ValueGeneratedNever();

            stage.Property(s => s.Name).IsRequired().HasMaxLength(200);
            stage.Property(s => s.Order).IsRequired();
            stage.Property(s => s.ProbabilityPercent).IsRequired().HasPrecision(5, 2);
        });

        builder.Metadata.FindNavigation(nameof(SalesMethod.Stages))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
    }
}

// ── SalesTerritory ────────────────────────────────────────────────────────────

internal sealed class SalesTerritoryConfiguration : IEntityTypeConfiguration<SalesTerritory>
{
    public void Configure(EntityTypeBuilder<SalesTerritory> builder)
    {
        builder.ToTable("SalesTerritories");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new SalesTerritoryId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);

        // Rule 5.19: explicit ValueConverter — HasConversion<string>() crashes
        // in EF Core 10 with IConvertible during SQL literal generation.
        builder.Property(x => x.Type)
            .IsRequired()
            .HasConversion(SalesValueConverters.TerritoryTypeConverter)
            .HasMaxLength(50);

        builder.Property(x => x.Scope).HasMaxLength(500);
        builder.Property(x => x.IsActive).IsRequired();

        builder.OwnsMany(x => x.Representatives, rep =>
        {
            rep.ToTable("SalesRepresentatives");
            rep.WithOwner().HasForeignKey("SalesTerritoryId");

            rep.HasKey(r => r.Id);
            rep.Property(r => r.Id)
                .HasConversion(id => id.Value, v => new SalesRepresentativeId(v));

            rep.Property(r => r.UserId).IsRequired();
            rep.Property(r => r.FullName).IsRequired().HasMaxLength(300);
            rep.Property(r => r.Email).HasMaxLength(320);
            rep.Property(r => r.IsActive).IsRequired();
        });

        builder.Metadata.FindNavigation(nameof(SalesTerritory.Representatives))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
    }
}

// ── Quote ─────────────────────────────────────────────────────────────────────

internal sealed class QuoteConfiguration : IEntityTypeConfiguration<Quote>
{
    public void Configure(EntityTypeBuilder<Quote> builder)
    {
        builder.ToTable("Quotes");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new QuoteId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });

        builder.Property(x => x.OpportunityId).IsRequired();

        builder.Property(x => x.QuoteNumber).IsRequired().HasMaxLength(100);
        builder.HasIndex(x => new { x.TenantId, x.QuoteNumber }).IsUnique();

        // Rule 5.19: explicit ValueConverter — HasConversion<string>() crashes
        // in EF Core 10 with IConvertible during SQL literal generation.
        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion(SalesValueConverters.QuoteStatusConverter)
            .HasMaxLength(50);

        builder.Property(x => x.ValidUntil).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);

        builder.OwnsMany(x => x.Lines, line =>
        {
            line.ToTable("QuoteLines");
            line.WithOwner().HasForeignKey("QuoteId");

            line.HasKey(l => l.Id);
            line.Property(l => l.Id).ValueGeneratedNever();

            line.Property(l => l.Description).IsRequired().HasMaxLength(500);
            line.Property(l => l.Quantity).IsRequired();
            line.Property(l => l.UnitPrice).IsRequired().HasPrecision(18, 4);
            line.Ignore(l => l.LineTotal);
        });

        builder.Ignore(x => x.TotalAmount);

        builder.Metadata.FindNavigation(nameof(Quote.Lines))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsOne(x => x.ApprovalAudit, audit =>
        {
            audit.ToTable("QuoteApprovals");
            audit.WithOwner().HasForeignKey("QuoteId");

            audit.Property(a => a.ApproverId)
                .IsRequired()
                .HasColumnName("ApproverId");

            audit.Property(a => a.ApproverName)
                .IsRequired()
                .HasMaxLength(300)
                .HasColumnName("ApproverName");

            audit.Property(a => a.ApproverRole)
                .IsRequired()
                .HasMaxLength(200)
                .HasColumnName("ApproverRole");

            audit.Property(a => a.MaxDiscountPercent)
                .IsRequired()
                .HasPrecision(5, 2)
                .HasColumnName("MaxDiscountPercent");

            audit.Property(a => a.ApprovedAt)
                .IsRequired()
                .HasColumnName("ApprovedAt");
        });
    }
}

// ── PriceList ─────────────────────────────────────────────────────────────────

internal sealed class PriceListConfiguration : IEntityTypeConfiguration<PriceList>
{
    public void Configure(EntityTypeBuilder<PriceList> builder)
    {
        builder.ToTable("PriceLists");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new PriceListId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId, x.IsActive });

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Version).IsRequired();
        builder.Property(x => x.EffectiveFrom).IsRequired();
        builder.Property(x => x.EffectiveTo);
        builder.Property(x => x.IsActive).IsRequired();

        builder.OwnsMany(x => x.Items, item =>
        {
            item.ToTable("PriceListItems");
            item.WithOwner().HasForeignKey("PriceListId");

            item.HasKey(i => i.Id);
            item.Property(i => i.Id).ValueGeneratedNever();

            item.Property(i => i.ProductCode).IsRequired().HasMaxLength(100);
            item.Property(i => i.Description).IsRequired().HasMaxLength(500);
            item.Property(i => i.UnitPrice).IsRequired().HasPrecision(18, 4);
            item.Property(i => i.CurrencyCode).IsRequired().HasMaxLength(3);
        });

        builder.Metadata.FindNavigation(nameof(PriceList.Items))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
    }
}

// ── SalesPipelineEntry ────────────────────────────────────────────────────────

internal sealed class SalesPipelineEntryConfiguration : IEntityTypeConfiguration<SalesPipelineEntry>
{
    public void Configure(EntityTypeBuilder<SalesPipelineEntry> builder)
    {
        builder.ToTable("SalesPipelineEntries");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new PipelineEntryId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(id => id.Value, v => new TenantId(v));
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.OpportunityId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.OpportunityId }).IsUnique();

        builder.Property(x => x.AccountId).IsRequired();
        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId, x.IsWon, x.IsLost });

        builder.Property(x => x.AccountName).IsRequired().HasMaxLength(300);
        builder.Property(x => x.OpportunityName).IsRequired().HasMaxLength(300);
        builder.Property(x => x.CurrentStage).IsRequired().HasMaxLength(200);
        builder.Property(x => x.EstimatedValue).IsRequired().HasPrecision(18, 4);
        builder.Property(x => x.ProbabilityPercent).IsRequired().HasPrecision(5, 2);
        builder.Property(x => x.IsWon).IsRequired();
        builder.Property(x => x.IsLost).IsRequired();
        builder.Property(x => x.LastUpdated).IsRequired();

        builder.Ignore(x => x.WeightedValue);
        builder.Ignore(x => x.IsOpen);
    }
}