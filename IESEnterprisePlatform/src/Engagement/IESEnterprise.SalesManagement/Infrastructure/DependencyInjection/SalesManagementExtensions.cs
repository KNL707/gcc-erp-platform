using IESEnterprise.CustomerRelationship.Domain.DomainEvents;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.Services;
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
                new TenantReadOnlySaveChangesInterceptor(
                    tenantCtx,
                    sp.GetRequiredService<ITenantStore>()),
                new PoolTenantConnectionInterceptor(
                    tenantCtx,
                    sp.GetRequiredService<ILoggerFactory>().CreateLogger<PoolTenantConnectionInterceptor>()));
        });

        // ── Repositories ───────────────────────────────────────────────────────
        services.AddScoped<ISalesMethodRepository, SqlServerSalesMethodRepository>();
        services.AddScoped<ISalesTerritoryRepository, SqlServerSalesTerritoryRepository>();
        services.AddScoped<IQuoteRepository, SqlServerQuoteRepository>();
        services.AddScoped<ISalesPipelineRepository, SqlServerSalesPipelineRepository>();


        // CPQ (Session 1) — no IOutboxDispatcher, no cross-context events yet.
        services.AddScoped<IProductRepository, SqlServerProductRepository>();
        services.AddScoped<IProductFamilyRepository, SqlServerProductFamilyRepository>();
        services.AddScoped<IProductBundleRepository, SqlServerProductBundleRepository>();
        services.AddScoped<IPriceBookRepository, SqlServerPriceBookRepository>();
        services.AddScoped<IPriceRuleRepository, SqlServerPriceRuleRepository>();
        services.AddScoped<IDiscountScheduleRepository, SqlServerDiscountScheduleRepository>();

        services.AddScoped<IPricingStrategy, ListPriceStrategy>();
        services.AddScoped<IPricingStrategy, PercentOfTotalStrategy>();
        services.AddScoped<IPricingStrategy, BlockPriceStrategy>();
        services.AddScoped<IPricingStrategy, CostPlusStrategy>();
        services.AddScoped<IPricingStrategy, AttributeBasedStrategy>();
        services.AddScoped<PricingEngine>();

        services.AddScoped<IProductCategoryRepository, SqlServerProductCategoryRepository>();
        services.AddScoped<ITagRepository, SqlServerTagRepository>();
        services.AddScoped<IProductTagRepository, SqlServerProductTagRepository>();
        services.AddScoped<IProductBundleLookupRepository, SqlServerProductBundleLookupRepository>();
        services.AddScoped<IUnitOfMeasureRepository, SqlServerUnitOfMeasureRepository>();

        // FC-3 — stage probability configuration
        services.AddScoped<IStageProbabilityConfigRepository, SqlServerStageProbabilityConfigRepository>();
        services.AddScoped<IStageProbabilityResolver, StageProbabilityResolver>();

        // FC-4 — currency & exchange rates
        services.AddScoped<IExchangeRateRepository, SqlServerExchangeRateRepository>();
        services.AddScoped<ITenantReportingCurrencyRepository, SqlServerTenantReportingCurrencyRepository>();
        services.AddSingleton<ICurrencyConverter, CurrencyConverter>();

        // FC-5 — territory account assignment + quotas
        services.AddScoped<ITerritoryAccountAssignmentRepository, SqlServerTerritoryAccountAssignmentRepository>();
        services.AddScoped<ISalesQuotaRepository, SqlServerSalesQuotaRepository>();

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
        configurator.AddConsumer<OpportunityStageAdvancedConsumer>();
        // FC-0 — pipeline integrity
        configurator.AddConsumer<OpportunityLostConsumer>();
        configurator.AddConsumer<OpportunityCreatedConsumer>();
        configurator.AddConsumer<OpportunityReassignedConsumer>();
        return configurator;
    }
}
