using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;
using IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence;

public sealed class SalesDbContext : DbContext
{
    private readonly ITenantSchemaResolver _schemaResolver;

    private string Schema => _schemaResolver.Resolve("sales");

    public DbSet<SalesMethod> SalesMethods => Set<SalesMethod>();
    public DbSet<SalesTerritory> SalesTerritories => Set<SalesTerritory>();
    public DbSet<Quote> Quotes => Set<Quote>();
    public DbSet<SalesPipelineEntry> PipelineEntries => Set<SalesPipelineEntry>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductFamily> ProductFamilies => Set<ProductFamily>();
    public DbSet<ProductBundle> ProductBundles => Set<ProductBundle>();
    public DbSet<PriceBook> PriceBooks => Set<PriceBook>();
    public DbSet<PriceRule> PriceRules => Set<PriceRule>();
    public DbSet<DiscountSchedule> DiscountSchedules => Set<DiscountSchedule>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<ProductTag> ProductTags => Set<ProductTag>();
    public DbSet<UnitOfMeasure> UnitsOfMeasure => Set<UnitOfMeasure>();
    public DbSet<ProductAttribute> ProductAttributes => Set<ProductAttribute>();

    // FC-3
    public DbSet<StageProbabilityConfig> StageProbabilityConfigs => Set<StageProbabilityConfig>();

    // FC-4
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();
    public DbSet<TenantReportingCurrency> TenantReportingCurrencies => Set<TenantReportingCurrency>();

    // FC-5
    public DbSet<TerritoryAccountAssignment> TerritoryAccountAssignments => Set<TerritoryAccountAssignment>();
    public DbSet<SalesQuota> SalesQuotas => Set<SalesQuota>();

    // FC-6
    public DbSet<ForecastPeriod> ForecastPeriods => Set<ForecastPeriod>();
    public DbSet<ForecastSubmission> ForecastSubmissions => Set<ForecastSubmission>();
    public DbSet<ForecastLine> ForecastLines => Set<ForecastLine>();

    public SalesDbContext(
        DbContextOptions<SalesDbContext> options,
        ITenantSchemaResolver schemaResolver)
        : base(options)
    {
        _schemaResolver = schemaResolver;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.ApplyConfiguration(new SalesMethodConfiguration());
        modelBuilder.ApplyConfiguration(new SalesTerritoryConfiguration());
        modelBuilder.ApplyConfiguration(new QuoteConfiguration());
        modelBuilder.ApplyConfiguration(new PriceBookConfiguration());
        modelBuilder.ApplyConfiguration(new SalesPipelineEntryConfiguration());

        modelBuilder.ApplyConfiguration(new ProductConfiguration());
        modelBuilder.ApplyConfiguration(new ProductAttributeConfiguration());
        modelBuilder.ApplyConfiguration(new ProductCostConfiguration());
        modelBuilder.ApplyConfiguration(new ProductFamilyConfiguration());
        modelBuilder.ApplyConfiguration(new ProductBundleConfiguration());
        modelBuilder.ApplyConfiguration(new ProductBundleComponentConfiguration());
        modelBuilder.ApplyConfiguration(new PriceRuleConfiguration());
        modelBuilder.ApplyConfiguration(new DiscountScheduleConfiguration());
        modelBuilder.ApplyConfiguration(new ProductCategoryConfiguration());
        modelBuilder.ApplyConfiguration(new TagConfiguration());
        modelBuilder.ApplyConfiguration(new ProductTagConfiguration());
        modelBuilder.ApplyConfiguration(new UnitOfMeasureConfiguration());

        modelBuilder.ApplyConfiguration(new StageProbabilityConfigConfiguration());
        modelBuilder.ApplyConfiguration(new ExchangeRateConfiguration());
        modelBuilder.ApplyConfiguration(new TenantReportingCurrencyConfiguration());
        modelBuilder.ApplyConfiguration(new TerritoryAccountAssignmentConfiguration());
        modelBuilder.ApplyConfiguration(new SalesQuotaConfiguration());

        // FC-6
        modelBuilder.ApplyConfiguration(new ForecastPeriodConfiguration());
        modelBuilder.ApplyConfiguration(new ForecastSubmissionConfiguration());
        modelBuilder.ApplyConfiguration(new ForecastLineConfiguration());

        base.OnModelCreating(modelBuilder);
    }
}
