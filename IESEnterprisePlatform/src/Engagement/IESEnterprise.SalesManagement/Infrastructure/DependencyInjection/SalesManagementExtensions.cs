using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Infrastructure.Messaging;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.SalesManagement.Infrastructure.DependencyInjection;

public static class SalesManagementExtensions
{
    public static IServiceCollection AddSalesManagement(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // ── DbContext ──────────────────────────────────────────────────────────
        services.AddDbContext<SalesDbContext>((sp, opts) =>
        {
            var resolver = sp.GetRequiredService<ITenantConnectionResolver>();
            var tenantCtx = sp.GetRequiredService<ITenantContext>();

            // Guard: MassTransit consumers run on background threads with no HTTP
            // context — ITenantContext.IsResolved is false in that scope.
            // This is the same guard applied in CustomerRelationshipExtensions.cs.
            // Fall back to the platform connection string so SalesDbContext can be
            // instantiated for the consumer scope. The consumer supplies TenantId
            // directly from the message payload, so queries remain tenant-scoped.
            //var connString = tenantCtx.IsResolved
            //    ? resolver.Resolve(tenantCtx.CurrentTenantSlug, "sales")
            //    : configuration.GetConnectionString("Platform")
            //      ?? "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=sa@2026;TrustServerCertificate=True;";
            var connString = tenantCtx.IsResolved
                ? resolver.Resolve(tenantCtx.CurrentTenantSlug, "sales")
                : throw new InvalidOperationException(
                    "SalesDbContext constructed with no resolved tenant context. This must never " +
                    "happen inside a MassTransit consumer once TenantContextConsumeFilter<T> is " +
                    "registered — if you see this, either the message is missing " +
                    "': ITenantScopedMessage', the filter isn't wired, or this context is being " +
                    "built outside any request/consumer scope entirely.");
            opts.UseSqlServer(connString, sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "sales");
                sql.EnableRetryOnFailure(maxRetryCount: 3);
                sql.CommandTimeout(30);
            });
            opts.AddInterceptors(
                            new TenantReadOnlySaveChangesInterceptor(tenantCtx,
                                            sp.GetRequiredService<ITenantStore>()),
                            new PoolTenantConnectionInterceptor(tenantCtx,
                            sp.GetRequiredService<ILoggerFactory>().CreateLogger<PoolTenantConnectionInterceptor>()));

        });

        // ── Repositories ───────────────────────────────────────────────────────
        services.AddScoped<ISalesMethodRepository, SqlServerSalesMethodRepository>();
        services.AddScoped<ISalesTerritoryRepository, SqlServerSalesTerritoryRepository>();
        services.AddScoped<IQuoteRepository, SqlServerQuoteRepository>();
        services.AddScoped<IPriceListRepository, SqlServerPriceListRepository>();
        services.AddScoped<ISalesPipelineRepository, SqlServerSalesPipelineRepository>();

        return services;
    }

    /// <summary>
    /// Registers the Sales MassTransit consumers into the bus configurator.
    /// Called from Api/Program.cs inside AddMassTransit.
    /// </summary>
    public static IBusRegistrationConfigurator AddSalesManagementConsumers(
        this IBusRegistrationConfigurator configurator)
    {
        configurator.AddConsumer<LeadConvertedConsumer>();
        configurator.AddConsumer<OpportunityWonConsumer>();
        return configurator;
    }
}