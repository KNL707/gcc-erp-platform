using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
using IESEnterprise.SalesManagement.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.SalesManagement.Infrastructure.Persistence;

public sealed class SalesDbContext : DbContext
{
    private readonly ITenantSchemaResolver _schemaResolver;
    private readonly ITenantContext _tenantContext;

    private string Schema => _schemaResolver.Resolve("sales");

    public DbSet<SalesMethod> SalesMethods => Set<SalesMethod>();
    public DbSet<SalesTerritory> SalesTerritories => Set<SalesTerritory>();
    public DbSet<Quote> Quotes => Set<Quote>();
    public DbSet<PriceList> PriceLists => Set<PriceList>();
    public DbSet<SalesPipelineEntry> PipelineEntries => Set<SalesPipelineEntry>();

    public SalesDbContext(
        DbContextOptions<SalesDbContext> options,
        ITenantSchemaResolver schemaResolver,
        ITenantContext tenantContext)
        : base(options)
    {
        _schemaResolver = schemaResolver;
        _tenantContext = tenantContext;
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

        // Global query filters.
        // Using raw Guid comparison via EF.Property to avoid IConvertible crash
        // that occurs when TenantId VO passes through ValueConverter.Sanitize
        // in EF Core 10 (v9 rule 5.11 — use raw parameterised SQL or EF.Property).
        var tenantId = _tenantContext.CurrentTenantId.Value;

        modelBuilder.Entity<SalesMethod>()
            .HasQueryFilter(x => EF.Property<TenantId>(x, "TenantId") == _tenantContext.CurrentTenantId);

        modelBuilder.Entity<SalesTerritory>()
            .HasQueryFilter(x => EF.Property<TenantId>(x, "TenantId") == _tenantContext.CurrentTenantId);

        modelBuilder.Entity<Quote>()
            .HasQueryFilter(x => EF.Property<TenantId>(x, "TenantId") == _tenantContext.CurrentTenantId);

        modelBuilder.Entity<PriceList>()
            .HasQueryFilter(x => EF.Property<TenantId>(x, "TenantId") == _tenantContext.CurrentTenantId);

        modelBuilder.Entity<SalesPipelineEntry>()
            .HasQueryFilter(x => EF.Property<TenantId>(x, "TenantId") == _tenantContext.CurrentTenantId);

        base.OnModelCreating(modelBuilder);
    }
}