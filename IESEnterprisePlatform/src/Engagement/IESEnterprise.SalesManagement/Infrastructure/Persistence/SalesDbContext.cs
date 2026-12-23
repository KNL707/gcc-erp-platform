using DocumentFormat.OpenXml.Office2016.Drawing.ChartDrawing;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Domain.Entities;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;
using IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence;

public sealed class SalesDbContext : DbContext
{
    private readonly ITenantSchemaResolver _schemaResolver;

    // ITenantContext deliberately NOT stored — global query filters using the
    // TenantId VO trigger IConvertible / Sanitize crash in EF Core 10 (v9 rule 5.11).
    // Tenant isolation is enforced at repository level via EF.Property comparisons.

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
    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();
    public DbSet<CommissionPlan> CommissionPlans => Set<CommissionPlan>();
    public DbSet<CommissionRecord> CommissionRecords => Set<CommissionRecord>();
    // SLS-15A durable outbox
    public DbSet<SalesOutboxMessage> SalesOutboxMessages => Set<SalesOutboxMessage>();
    // SLS-15B-1
    public DbSet<Customer> Customers => Set<Customer>();
    // SLS-18
    public DbSet<TerritoryAssignmentRule> TerritoryAssignmentRules => Set<TerritoryAssignmentRule>();
    public DbSet<TenantFiscalSettings> TenantFiscalSettings => Set<TenantFiscalSettings>();
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();
    public DbSet<StageProbabilitySetting> StageProbabilitySetting => Set<StageProbabilitySetting>();
    public DbSet<SalesContract> SalesContracts => Set<SalesContract>();
    public DbSet<ContractCallOffEntry> ContractCallOffEntries => Set<ContractCallOffEntry>();
    public DbSet<CallList> CallLists => Set<CallList>();
    // CM-1 / CM-12 catalogues & tenant defaults
    public DbSet<PaymentTerm> PaymentTerms => Set<PaymentTerm>();
    public DbSet<SalesLookup> SalesLookups => Set<SalesLookup>();
    public DbSet<SalesTenantSettings> SalesTenantSettings => Set<SalesTenantSettings>();
    public DbSet<CustomerCreditLimitHistory> CustomerCreditLimitHistory => Set<CustomerCreditLimitHistory>();
    public DbSet<Domain.Entities.CustomerRelationship> CustomerRelationships => Set<Domain.Entities.CustomerRelationship>();
    public DbSet<CustomerTaxRegistration> CustomerTaxRegistrations => Set<CustomerTaxRegistration>();
    public DbSet<CustomerTaxExemption> CustomerTaxExemptions => Set<CustomerTaxExemption>();
    public DbSet<SalesTenantSettings> SalesTenantSettings => Set<SalesTenantSettings>();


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

        // Explicit registration — ApplyConfigurationsFromAssembly is broken at
        // design-time for internal sealed classes in EF Core 10 (rule 5.13).
        modelBuilder.ApplyConfiguration(new SalesMethodConfiguration());
        modelBuilder.ApplyConfiguration(new SalesTerritoryConfiguration());
        modelBuilder.ApplyConfiguration(new QuoteConfiguration());
        modelBuilder.ApplyConfiguration(new QuoteCurrencyAndTaxConfiguration());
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
        modelBuilder.ApplyConfiguration(new SalesOrderConfiguration());
        modelBuilder.ApplyConfiguration(new CommissionPlanConfiguration());
        modelBuilder.ApplyConfiguration(new CommissionRecordConfiguration());
        modelBuilder.ApplyConfiguration(new SalesOutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerConfiguration());
        modelBuilder.ApplyConfiguration(new StageProbabilitySettingConfiguration());
        modelBuilder.ApplyConfiguration(new TenantFiscalSettingsConfiguration());
        modelBuilder.ApplyConfiguration(new ExchangeRateConfiguration());
        modelBuilder.ApplyConfiguration(new TerritoryAssignmentRuleConfiguration());
        modelBuilder.ApplyConfiguration(new SalesContractConfiguration());
        modelBuilder.ApplyConfiguration(new ContractCallOffEntryConfiguration());
        modelBuilder.ApplyConfiguration(new CallListConfiguration());
        modelBuilder.ApplyConfiguration(new PaymentTermConfiguration());
        modelBuilder.ApplyConfiguration(new SalesLookupConfiguration());
        modelBuilder.ApplyConfiguration(new SalesTenantSettingsConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerCommercialConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerCreditLimitHistoryConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerRelationshipConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerTaxRegistrationConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerTaxExemptionConfiguration());

        base.OnModelCreating(modelBuilder);
    }
}
