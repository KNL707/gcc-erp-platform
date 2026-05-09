using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;
using IESEnterprise.SalesManagement.Domain.Aggregates;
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
        _tenantContext  = tenantContext;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SalesDbContext).Assembly);

        // Global query filters — every query automatically scoped to current tenant.
        // TenantId is stored as Guid (via HasConversion); compare VO to VO.
        modelBuilder.Entity<SalesMethod>()
            .HasQueryFilter(x => x.TenantId == _tenantContext.CurrentTenantId);

        modelBuilder.Entity<SalesTerritory>()
            .HasQueryFilter(x => x.TenantId == _tenantContext.CurrentTenantId);

        modelBuilder.Entity<Quote>()
            .HasQueryFilter(x => x.TenantId == _tenantContext.CurrentTenantId);

        modelBuilder.Entity<PriceList>()
            .HasQueryFilter(x => x.TenantId == _tenantContext.CurrentTenantId);

        modelBuilder.Entity<SalesPipelineEntry>()
            .HasQueryFilter(x => x.TenantId == _tenantContext.CurrentTenantId);

        base.OnModelCreating(modelBuilder);
    }
}
