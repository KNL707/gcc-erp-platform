using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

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

    public static readonly ValueConverter<PriceRuleOperator, string> PriceRuleOperatorConverter =
             new ValueConverter<PriceRuleOperator, string>(
                 v => v.ToString(),
                 v => Enum.Parse<PriceRuleOperator>(v));


    public static readonly ValueConverter<TenantId, Guid> TenantIdConverter =
        new(id => id.Value, v => new TenantId(v));

    public static readonly ValueConverter<ProductId, Guid> ProductIdConverter =
        new(id => id.Value, v => new ProductId(v));

    public static readonly ValueConverter<ProductId?, Guid?> NullableProductIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new ProductId(v.Value));

    public static readonly ValueConverter<ProductAttributeId, Guid> ProductAttributeIdConverter =
        new(id => id.Value, v => new ProductAttributeId(v));

    public static readonly ValueConverter<ProductFamilyId, Guid> ProductFamilyIdConverter =
        new(id => id.Value, v => new ProductFamilyId(v));

    public static readonly ValueConverter<ProductFamilyId?, Guid?> NullableProductFamilyIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new ProductFamilyId(v.Value));

    public static readonly ValueConverter<HardwareTypeId?, Guid?> NullableHardwareTypeIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new HardwareTypeId(v.Value));

    public static readonly ValueConverter<CpuSpecificationId?, Guid?> NullableCpuSpecificationIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new CpuSpecificationId(v.Value));

    public static readonly ValueConverter<RegionId?, Guid?> NullableRegionIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new RegionId(v.Value));

    public static readonly ValueConverter<PricingTableId?, Guid?> NullablePricingTableIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new PricingTableId(v.Value));

    public static readonly ValueConverter<CostScheduleId?, Guid?> NullableCostScheduleIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new CostScheduleId(v.Value));

    public static readonly ValueConverter<DiscountScheduleId?, Guid?> NullableDiscountScheduleIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new DiscountScheduleId(v.Value));

    public static readonly ValueConverter<CurrencyCode, string> CurrencyCodeConverter =
        new(c => c.Code, v => CurrencyCode.Create(v));

    public static readonly ValueConverter<ProductCostId, Guid> ProductCostIdConverter =
        new(id => id.Value, v => new ProductCostId(v));
    public static readonly ValueConverter<ProductCostId?, Guid?> NullableProductCostIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new ProductCostId(v.Value));

    public static readonly ValueConverter<ProductBundleId, Guid> ProductBundleIdConverter =
        new(id => id.Value, v => new ProductBundleId(v));
    public static readonly ValueConverter<ProductBundleId?, Guid?> NullableProductBundleIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new ProductBundleId(v.Value));

    public static readonly ValueConverter<ProductBundleComponentId, Guid> ProductBundleComponentIdConverter =
        new(id => id.Value, v => new ProductBundleComponentId(v));
    public static readonly ValueConverter<ProductBundleComponentId?, Guid?> NullableProductBundleComponentIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new ProductBundleComponentId(v.Value));

    public static readonly ValueConverter<TagId?, Guid?> TagIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new TagId(v.Value));
    public static readonly ValueConverter<TagId, Guid> NullableTagIdConverter =
        new(id => id.Value, v => new TagId(v));

    public static readonly ValueConverter<PricingMethod, string> PricingMethodConverter =
        new(v => v.ToString(), v => Enum.Parse<PricingMethod>(v));

    public static readonly ValueConverter<SubscriptionPricingType?, string?> SubscriptionPricingTypeConverter =
        new(v => v == null ? null : v.ToString(),
            v => v == null ? null : Enum.Parse<SubscriptionPricingType>(v));

    public static readonly ValueConverter<BlockPricingDimension, string> BlockPricingDimensionConverter =
        new(v => v.ToString(), v => Enum.Parse<BlockPricingDimension>(v));

    public static readonly ValueConverter<PercentOfTotalBase?, string?> PercentOfTotalBaseConverter =
        new(v => v == null ? null : v.ToString(),
            v => v == null ? null : Enum.Parse<PercentOfTotalBase>(v));

    public static readonly ValueConverter<TermDiscountLevel?, string?> TermDiscountLevelConverter =
        new(v => v == null ? null : v.ToString(),
            v => v == null ? null : Enum.Parse<TermDiscountLevel>(v));

    public static readonly ValueConverter<AssetConversionBehavior, string> AssetConversionBehaviorConverter =
        new(v => v.ToString(), v => Enum.Parse<AssetConversionBehavior>(v));

    public static readonly ValueConverter<AssetAmendmentBehavior?, string?> AssetAmendmentBehaviorConverter =
        new(v => v == null ? null : v.ToString(),
            v => v == null ? null : Enum.Parse<AssetAmendmentBehavior>(v));

    public static readonly ValueConverter<SubscriptionType, string> SubscriptionTypeConverter =
        new(v => v.ToString(), v => Enum.Parse<SubscriptionType>(v));

    public static readonly ValueConverter<ChargeType, string> ChargeTypeConverter =
        new(v => v.ToString(), v => Enum.Parse<ChargeType>(v));

    public static readonly ValueConverter<BillingType?, string?> BillingTypeConverter =
        new(v => v == null ? null : v.ToString(),
            v => v == null ? null : Enum.Parse<BillingType>(v));

    public static readonly ValueConverter<ProductAttributeType, string> ProductAttributeTypeConverter =
        new(v => v.ToString(), v => Enum.Parse<ProductAttributeType>(v));
    public static readonly ValueConverter<ProductAttributeId?, Guid?> NullableProductAttributeIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new ProductAttributeId(v.Value));

    public static readonly ValueConverter<ProductCategoryId, Guid> ProductCategoryIdConverter =
    new(id => id.Value, v => new ProductCategoryId(v));
    public static readonly ValueConverter<ProductCategoryId?, Guid?> NullableProductCategoryIdConverter =
    new(id => id == null ? (Guid?)null : id.Value,
        v => v == null ? null : new ProductCategoryId(v.Value));

    public static readonly ValueConverter<PriceBookId, Guid> PriceBookIdConverter =
        new(id => id.Value, v => new PriceBookId(v));
    public static readonly ValueConverter<PriceBookId?, Guid?> NullablePriceBookIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new PriceBookId(v.Value));

    public static readonly ValueConverter<PriceBookEntryId, Guid> PriceBookEntryIdConverter =
        new(id => id.Value, v => new PriceBookEntryId(v));
    public static readonly ValueConverter<PriceBookEntryId?, Guid?> NullablePriceBookEntryIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new PriceBookEntryId(v.Value));

    public static readonly ValueConverter<ProductTagId, Guid> ProductTagIdConverter =
        new(id => id.Value, v => new ProductTagId(v));
    public static readonly ValueConverter<ProductTagId?, Guid?> NullableProductTagIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new ProductTagId(v.Value));


    public static readonly ValueConverter<UnitOfMeasureId, Guid> UnitOfMeasureIdConverter =
        new(id => id.Value, v => new UnitOfMeasureId(v));
    public static readonly ValueConverter<UnitOfMeasureId?, Guid?> NullableUnitOfMeasureIdConverter =
        new(id => id == null ? (Guid?)null : id.Value,
            v => v == null ? null : new UnitOfMeasureId(v.Value));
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
            .HasConversion(SalesValueConverters.TenantIdConverter);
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
            .HasConversion(SalesValueConverters.TenantIdConverter);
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
            .HasConversion(SalesValueConverters.TenantIdConverter);
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId });

        // Nullable — standalone quotes (no linked Opportunity) are now
        // allowed. Migration required: AddQuoteOpportunityIdNullable.
        builder.Property(x => x.OpportunityId);

        builder.Property(x => x.QuoteNumber).IsRequired().HasMaxLength(100);
        builder.HasIndex(x => new { x.TenantId, x.QuoteNumber }).IsUnique();


        builder.Property(x => x.AccountId);
        builder.Property(x => x.CustomerId);
        builder.Property(x => x.ContactId);
        builder.Property(x => x.SalesRepUserId);
        builder.Property(x => x.AdditionalDiscountPercent).HasPrecision(5, 2);
        builder.Property(x => x.MarkupPercent).HasPrecision(5, 2);

        builder.Ignore(x => x.CustomerTotal);
        builder.Ignore(x => x.TotalDiscountPercent);


        // Rule 5.19: explicit ValueConverter — HasConversion<string>() crashes
        // in EF Core 10 with IConvertible during SQL literal generation.
        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion(SalesValueConverters.QuoteStatusConverter)
            .HasMaxLength(50);

        builder.Property(x => x.ValidUntil).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        // SLS-09 — public buyer token
        builder.Property(x => x.PublicAccessToken).HasMaxLength(64);
        builder.HasIndex(x => x.PublicAccessToken)
            .IsUnique()
            .HasFilter("[PublicAccessToken] IS NOT NULL");
        builder.Property(x => x.PublicAccessTokenIssuedAt);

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

            // NEW — CPQ pricing metadata (nullable, additive, rule 5.24)
            line.Property(l => l.ProductId);
            line.Property(l => l.AppliedPricingMethod).HasMaxLength(50);
            line.Property(l => l.PriceBookEntryId);
            line.Property(l => l.ListUnitPrice).HasPrecision(18, 4);

            line.Property(l => l.ParentQuoteLineId);
            line.Property(l => l.QuoteLineGroupId);

        });

        builder.Ignore(x => x.TotalAmount);

        builder.Metadata.FindNavigation(nameof(Quote.Lines))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);
        builder.OwnsMany(x => x.Groups, group =>
        {
            group.ToTable("QuoteLineGroups");
            group.WithOwner().HasForeignKey("QuoteId");

            group.HasKey(g => g.Id);
            group.Property(g => g.Id).ValueGeneratedNever();

            group.Property(g => g.Name).IsRequired().HasMaxLength(200);
            group.Property(g => g.SortOrder).IsRequired();
        });

        builder.Metadata.FindNavigation(nameof(Quote.Groups))!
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
            audit.Property(a => a.TriggeredByDiscountThreshold)
                .HasColumnName("TriggeredByDiscountThreshold");

            audit.Property(a => a.RequiredApproverRole)
                .HasMaxLength(200)
                .HasColumnName("RequiredApproverRole");
        });
    }
}


// ── PriceList ─────────────────────────────────────────────────────────────────

// REPLACE the "── PriceList ──" section in SalesConfigurations.cs with this.

// ── PriceBook ─────────────────────────────────────────────────────────────────
// Renamed/evolved from PriceListConfiguration (Session 1.5).
// BusinessUnitId is now NULLABLE (tenant-wide when null) — see PriceBook.cs.
// PriceBookEntry keys off ProductId (FK to Product) instead of a flat string
// ProductCode. Rule 5.19: single named converter for ProductId, relationship
// declared once from the PriceBook (owner) side only.

internal sealed class PriceBookConfiguration : IEntityTypeConfiguration<PriceBook>
{
    public void Configure(EntityTypeBuilder<PriceBook> builder)
    {
        builder.ToTable("PriceBooks");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new PriceBookId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(SalesValueConverters.TenantIdConverter);
        builder.HasIndex(x => x.TenantId);

        // NULLABLE — null = tenant-wide PriceBook. Non-null = BU-restricted.
        // Rule 5.6 nullable-VO/Guid pattern: stored as a plain nullable column,
        // no HasConversion needed since BusinessUnitId is a raw Guid? here
        // (not a VO), matching how Quote/Product/SalesMethod already store it.
        builder.Property(x => x.BusinessUnitId);
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId, x.IsActive });

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Version).IsRequired();
        builder.Property(x => x.EffectiveFrom).IsRequired();
        builder.Property(x => x.EffectiveTo);
        builder.Property(x => x.IsActive).IsRequired();

        builder.OwnsMany(x => x.Entries, entry =>
        {
            entry.ToTable("PriceBookEntries");
            entry.WithOwner().HasForeignKey("PriceBookId");

            entry.HasKey(e => e.Id);
            entry.Property(e => e.Id)
                .HasConversion(id => id.Value, v => new PriceBookEntryId(v));

            // ProductId FK — single named converter (rule 5.19), reuse
            // SalesValueConverters if you add a ProductIdConverter there;
            // shown inline here since the converter wasn't in the file I
            // was given — move to SalesValueConverters if one already exists
            // for ProductId elsewhere (e.g. in Product's own configuration).
            entry.Property(e => e.ProductId)
                .IsRequired()
                .HasConversion(SalesValueConverters.ProductIdConverter);
            entry.HasIndex("ProductId");

            entry.Property(e => e.UnitPrice).IsRequired().HasPrecision(18, 4);

            // CurrencyCode is a record VO wrapping a validated 3-char string —
            // explicit named converter per rule 5.19 (NOT HasConversion<string>()
            // shorthand, which crashes with IConvertible on this EF Core version).
            entry.Property(e => e.CurrencyCode)
                .IsRequired()
                .HasConversion(
                    new ValueConverter<CurrencyCode, string>(
                        c => c.Code,
                        v => CurrencyCode.Create(v)))
                .HasMaxLength(3);
        });

        builder.Metadata.FindNavigation(nameof(PriceBook.Entries))!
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
            .HasConversion(SalesValueConverters.TenantIdConverter);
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

        builder.Property(x => x.ReadinessScore);
        builder.Property(x => x.PurchaseLikelihood).HasMaxLength(20);
    }
}


// ── PriceRule ─────────────────────────────────────────────────────────────────

public sealed class PriceRuleConfiguration : IEntityTypeConfiguration<PriceRule>
{
    public void Configure(EntityTypeBuilder<PriceRule> builder)
    {
        builder.ToTable("PriceRules");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new PriceRuleId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(SalesValueConverters.TenantIdConverter);
        builder.HasIndex(x => x.TenantId);

        // Nullable — null = tenant-wide (Session 0 pattern, same as PriceBook).
        builder.Property(x => x.BusinessUnitId);
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId, x.IsActive });

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.Priority).IsRequired();
        builder.Property(x => x.DiscountPercent).IsRequired().HasPrecision(5, 2);

        builder.OwnsMany(x => x.Conditions, condition =>
        {
            condition.ToTable("PriceRuleConditions");
            condition.WithOwner().HasForeignKey("PriceRuleId");

            condition.HasKey(c => c.Id);
            condition.Property(c => c.Id)
                .HasConversion(id => id.Value, v => new PriceRuleConditionId(v));

            condition.Property(c => c.FieldName).IsRequired().HasMaxLength(200);

            // FIX: explicit named converter, not HasConversion<string>()
            // shorthand — this was the confirmed crash cause.
            condition.Property(c => c.Operator)
                .IsRequired()
                .HasConversion(SalesValueConverters.PriceRuleOperatorConverter)
                .HasMaxLength(20);

            condition.Property(c => c.Value).IsRequired().HasMaxLength(500);
        });

        builder.Metadata.FindNavigation(nameof(PriceRule.Conditions))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(x => x.DomainEvents);
    }
}

// ── DiscountSchedule ──────────────────────────────────────────────────────────

public sealed class DiscountScheduleConfiguration : IEntityTypeConfiguration<DiscountSchedule>
{
    public void Configure(EntityTypeBuilder<DiscountSchedule> builder)
    {
        builder.ToTable("DiscountSchedules");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .HasConversion(id => id.Value, v => new DiscountScheduleId(v));

        builder.Property(x => x.TenantId)
            .IsRequired()
            .HasConversion(SalesValueConverters.TenantIdConverter);
        builder.HasIndex(x => x.TenantId);

        builder.Property(x => x.BusinessUnitId);
        builder.HasIndex(x => new { x.TenantId, x.BusinessUnitId, x.IsActive });

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.EffectiveFrom);
        builder.Property(x => x.EffectiveTo);

        builder.OwnsMany(x => x.Tiers, tier =>
        {
            tier.ToTable("DiscountScheduleTiers");
            tier.WithOwner().HasForeignKey("DiscountScheduleId");

            tier.HasKey(t => t.Id);
            tier.Property(t => t.Id)
                .HasConversion(id => id.Value, v => new DiscountScheduleTierId(v));

            tier.Property(t => t.MinQuantity).IsRequired().HasPrecision(18, 4);
            tier.Property(t => t.MaxQuantity).HasPrecision(18, 4);
            tier.Property(t => t.DiscountPercent).IsRequired().HasPrecision(5, 2);
            tier.Property(t => t.SortOrder).IsRequired();
        });

        builder.Metadata.FindNavigation(nameof(DiscountSchedule.Tiers))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(x => x.DomainEvents);
    }
}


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
