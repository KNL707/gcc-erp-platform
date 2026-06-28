using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Infrastructure.Messaging;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.SalesManagement.Infrastructure.DependencyInjection;

public static class SalesManagementExtensions
{
    public static IServiceCollection AddSalesManagement(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<SalesDbContext>((sp, opts) =>
        {
            var resolver   = sp.GetRequiredService<ITenantConnectionResolver>();
            var tenantCtx  = sp.GetRequiredService<ITenantContext>();
            var connString = resolver.Resolve(tenantCtx.CurrentTenantSlug, "sales");

            opts.UseSqlServer(connString, sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "sales");
                sql.EnableRetryOnFailure(maxRetryCount: 3);
                sql.CommandTimeout(30);
            });
        });

        services.AddScoped<ISalesPipelineRepository, SqlServerSalesPipelineRepository>();
        services.AddScoped<IQuoteRepository, SqlServerQuoteRepository>();
        services.AddScoped<ISalesMethodRepository, SqlServerSalesMethodRepository>();
        services.AddScoped<ISalesTerritoryRepository, SqlServerSalesTerritoryRepository>();
        services.AddScoped<IPriceListRepository, SqlServerPriceListRepository>();

        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(typeof(SalesManagementExtensions).Assembly));

        return services;
    }

    public static IBusRegistrationConfigurator AddSalesManagementConsumers(
    this IBusRegistrationConfigurator configurator)
    {
        configurator.AddConsumer<LeadConvertedConsumer>();
        configurator.AddConsumer<OpportunityWonConsumer>();
        return configurator;
    }
}
