using IESEnterprise.FinancialLedger.Domain.Aggregates;
using IESEnterprise.FinancialLedger.Infrastructure.Persistence.Configurations;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;

namespace IESEnterprise.FinancialLedger.Infrastructure.Persistence;

public sealed class LedgerDbContext : DbContext
{
    private readonly string _schema;

    public LedgerDbContext(
        DbContextOptions<LedgerDbContext> options,
        ITenantSchemaResolver schemaResolver) : base(options)
    {
        _schema = schemaResolver.Resolve("ledger");
    }

    public DbSet<PrimaryLedger> PrimaryLedgers => Set<PrimaryLedger>();
    public DbSet<ChartOfAccounts> ChartsOfAccounts => Set<ChartOfAccounts>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(_schema);
        modelBuilder.ApplyConfiguration(new PrimaryLedgerConfiguration());
        modelBuilder.ApplyConfiguration(new ChartOfAccountsConfiguration());
    }
}
