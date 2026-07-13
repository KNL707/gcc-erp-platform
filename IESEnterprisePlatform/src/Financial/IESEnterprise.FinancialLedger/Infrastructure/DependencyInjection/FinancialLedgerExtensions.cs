
using IESEnterprise.FinancialLedger.Domain.Ports.Repositories;
using IESEnterprise.FinancialLedger.Infrastructure.Persistence;
using IESEnterprise.FinancialLedger.Infrastructure.Persistence.Repositories;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.FinancialLedger.Infrastructure.DependencyInjection;

public static class FinancialLedgerExtensions
{
    public static IServiceCollection AddFinancialLedger(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<LedgerDbContext>((sp, opts) =>
        {
            var resolver = sp.GetRequiredService<ITenantConnectionResolver>();
            var tenantCtx = sp.GetRequiredService<ITenantContext>();
            var connString = resolver.Resolve(tenantCtx.CurrentTenantSlug, "ledger");

            opts.UseSqlServer(connString, sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "ledger");
                sql.EnableRetryOnFailure(maxRetryCount: 3);
                sql.CommandTimeout(30);
            });
            opts.AddInterceptors(
                new TenantReadOnlySaveChangesInterceptor(tenantCtx, sp.GetRequiredService<ITenantStore>()),
                new PoolTenantConnectionInterceptor(tenantCtx,
                            sp.GetRequiredService<ILoggerFactory>().CreateLogger<PoolTenantConnectionInterceptor>()));
        });

        services.AddScoped<IPrimaryLedgerRepository, SqlServerPrimaryLedgerRepository>();
        services.AddScoped<IChartOfAccountsRepository, SqlServerChartOfAccountsRepository>();

        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(typeof(FinancialLedgerExtensions).Assembly));

        return services;
    }
}
