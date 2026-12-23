using IESEnterprise.CustomerRelationship.Domain;
using IESEnterprise.Platform.Multitenancy;
using IESEnterprise.SalesManagement.Application.Commands;
using IESEnterprise.SalesManagement.Application.Services;
using IESEnterprise.SalesManagement.Domain.Ports;
using IESEnterprise.SalesManagement.Domain.Ports.Repositories;
using IESEnterprise.SalesManagement.Domain.Services;
using IESEnterprise.SalesManagement.Infrastructure.Messaging;
using IESEnterprise.SalesManagement.Infrastructure.Persistence;
using IESEnterprise.SalesManagement.Infrastructure.Persistence.Repositories;
using IESEnterprise.SalesManagement.Infrastructure.Services;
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

        // ── SLS-15A durable outbox (Campaign/CRM shape — not MassTransit EF outbox) ─
        services.AddScoped<SalesOutboxDispatcher>();
        services.AddHostedService<SalesOutboxPublisher>();

        // ── Repositories ───────────────────────────────────────────────────────
        services.AddScoped<ISalesMethodRepository, SqlServerSalesMethodRepository>();
        services.AddScoped<ISalesTerritoryRepository, SqlServerSalesTerritoryRepository>();
        services.AddScoped<IQuoteRepository, SqlServerQuoteRepository>();
        services.AddScoped<ISalesPipelineRepository, SqlServerSalesPipelineRepository>();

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

        // SLS-04 — margin floor + discount approver role ladder (ADR-024 Phase-1)
        services.Configure<MarginFloorOptions>(configuration.GetSection(MarginFloorOptions.SectionName));
        services.AddSingleton<IESEnterprise.SalesManagement.Domain.Services.ApproverRoleResolver>();
        services.AddScoped<MarginFloorEvaluator>();

        services.AddScoped<IProductCategoryRepository, SqlServerProductCategoryRepository>();
        services.AddScoped<ITagRepository, SqlServerTagRepository>();
        services.AddScoped<IProductTagRepository, SqlServerProductTagRepository>();
        services.AddScoped<IProductBundleLookupRepository, SqlServerProductBundleLookupRepository>();
        services.AddScoped<IUnitOfMeasureRepository, SqlServerUnitOfMeasureRepository>();

        // SLS-06 / SLS-10c
        services.AddScoped<ISalesOrderRepository, SqlServerSalesOrderRepository>();
        services.AddScoped<ICommissionPlanRepository, SqlServerCommissionPlanRepository>();
        services.AddScoped<ICommissionRecordRepository, SqlServerCommissionRecordRepository>();
        services.AddScoped<SalesOrderNumberAllocator>();

        // SLS-15B-1 Customer master
        services.AddScoped<ICustomerRepository, SqlServerCustomerRepository>();
        services.AddScoped<CustomerNumberAllocator>();
        services.AddScoped<CustomerFromCrmResolver>();
        services.AddScoped<PipelineReconcileService>();
        services.AddScoped<ForecastRollupService>();
        services.AddScoped<ContractCallOffService>();

        // SLS-18 — territory routing rules
        services.AddScoped<ITerritoryAssignmentRuleRepository, SqlServerTerritoryAssignmentRuleRepository>();
        // SLS-22 — contract numbering (same lifetime as SalesOrderNumberAllocator; match it)
        services.AddScoped<ContractNumberAllocator>();
        //SLS-25 — call list work queue
        services.AddScoped<ICallListRepository, SqlServerCallListRepository>();
        services.AddScoped<ICreditExposurePort, SalesConfirmedOrdersCreditExposureAdapter>();
        services.AddScoped<ICustomerRepository, SqlServerCustomerRepository>();
        services.AddScoped<ICreditFamilyService, CreditFamilyService>();
        // CM-7 / Customer Tax & Credit Limit repositories
        services.AddScoped<ICustomerRelationshipRepository, SqlServerCustomerRelationshipRepository>();
        services.AddScoped<ICustomerTaxRegistrationRepository, SqlServerCustomerTaxRegistrationRepository>();
        services.AddScoped<ICustomerTaxExemptionRepository, SqlServerCustomerTaxExemptionRepository>();
        services.AddScoped<ICustomerCreditLimitHistoryRepository, SqlServerCustomerCreditLimitHistoryRepository>();
        services.AddScoped<CustomerDefaultsApplicator>();
        services.AddScoped<ISalesTenantSettingsRepository, SqlServerSalesTenantSettingsRepository>();
        services.AddScoped<ISalesLookupRepository, SqlServerSalesLookupRepository>();
        services.AddScoped<IPaymentTermRepository, SqlServerPaymentTermRepository>();
        services.AddScoped<TenantAwareCustomerDefaultsApplicator>();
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
        configurator.AddConsumer<OpportunityLostConsumer>(); // P2-05
        configurator.AddConsumer<OpportunityStageAdvancedConsumer>();
        // SLS-07 — commission on order confirm / clawback on cancel
        configurator.AddConsumer<SalesOrderConfirmedConsumer>();
        configurator.AddConsumer<SalesOrderCancelledConsumer>();
        configurator.AddConsumer<AccountMergedSalesConsumer>(); // 17a
        configurator.AddConsumer<CustomerMergedSalesConsumer>(); // 17b
        
        return configurator;
    }
}
