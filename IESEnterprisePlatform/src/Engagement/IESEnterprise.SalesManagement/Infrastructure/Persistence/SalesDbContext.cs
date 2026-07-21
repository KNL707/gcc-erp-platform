using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence;

public sealed class SalesDbContext : DbContext
{
    private readonly ITenantSchemaResolver _schemaResolver;

    // ITenantContext deliberately NOT stored — global query filters using the
    // TenantId VO trigger IConvertible / Sanitize crash in EF Core 10 (v9 rule 5.11).
    // Tenant isolation is enforced at repository level via EF.Property<Guid> comparisons.

    private string Schema => _schemaResolver.Resolve("sales");

    public DbSet<SalesMethod> SalesMethods => Set<SalesMethod>();
    public DbSet<SalesTerritory> SalesTerritories => Set<SalesTerritory>();
    public DbSet<Quote> Quotes => Set<Quote>();
    public DbSet<PriceList> PriceLists => Set<PriceList>();
    public DbSet<SalesPipelineEntry> PipelineEntries => Set<SalesPipelineEntry>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductFamily> ProductFamilies => Set<ProductFamily>();
    public DbSet<ProductBundle> ProductBundles => Set<ProductBundle>();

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
        modelBuilder.ApplyConfiguration(new PriceListConfiguration());
        modelBuilder.ApplyConfiguration(new SalesPipelineEntryConfiguration());

        modelBuilder.ApplyConfiguration(new ProductConfiguration());
        modelBuilder.ApplyConfiguration(new ProductAttributeConfiguration());
        modelBuilder.ApplyConfiguration(new ProductCostConfiguration());
        modelBuilder.ApplyConfiguration(new ProductFamilyConfiguration());
        modelBuilder.ApplyConfiguration(new ProductBundleConfiguration());
        modelBuilder.ApplyConfiguration(new ProductBundleComponentConfiguration());

        // No global query filters — removed to prevent IConvertible / Sanitize
        // crash in EF Core 10 when TenantId VO passes through ValueConverter.
        // Every repository method includes explicit TenantId + BusinessUnitId
        // WHERE clauses using EF.Property<Guid> for defence-in-depth.

        base.OnModelCreating(modelBuilder);
    }
}