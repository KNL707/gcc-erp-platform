using IESEnterprise.CampaignManagement.Application.Services;
using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Application.Services.Ai;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Infrastructure.Import;
using IESEnterprise.CustomerRelationship.Infrastructure.Messaging;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Repositories;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IESEnterprise.CustomerRelationship.Infrastructure.DependencyInjection;

public static class CustomerRelationshipExtensions
{
    public static IServiceCollection AddCustomerRelationship(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // ── DbContext ──────────────────────────────────────────────────────────
        services.AddDbContext<CrmDbContext>((sp, opts) =>
        {
            var resolver = sp.GetRequiredService<ITenantConnectionResolver>();
            var tenantCtx = sp.GetRequiredService<ITenantContext>();

            var connString = tenantCtx.IsResolved
                ? resolver.Resolve(tenantCtx.CurrentTenantSlug, "crm")
                : throw new InvalidOperationException(
                    "CrmDbContext was constructed with no resolved ITenantContext. This is " +
                    "expected inside a MassTransit consumer scope until Session 1.5 " +
                    "(TenantContextConsumeFilter) is wired up — see " +
                    "RLS_Session_1_5_Tenant_Context_For_Consumers.md. Failing loudly here " +
                    "instead of silently connecting to ConnectionStrings:Platform, which " +
                    "would risk writing this tenant's data into the wrong database.");

            opts.UseSqlServer(connString, sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "crm");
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
        services.AddScoped<IAccountRepository, SqlServerAccountRepository>();
        services.AddScoped<IAccountImportFileParser, AccountImportFileParser>();
        services.AddScoped<IContactRepository, SqlServerContactRepository>();
        services.AddScoped<ILeadRepository, SqlServerLeadRepository>();
        services.AddScoped<IOpportunityRepository, SqlServerOpportunityRepository>();
        services.AddScoped<IOpportunityStageAttachmentRepository, SqlServerOpportunityStageAttachmentRepository>();
        services.AddScoped<IOpportunityStageHistoryRepository, SqlServerOpportunityStageHistoryRepository>();
        services.AddScoped<PoolTenantConnectionInterceptor>();
        services.AddScoped<CrmOutboxDispatcher>();
        services.AddScoped<IAiFieldValueRepository, SqlServerAiFieldValueRepository>();
        services.AddScoped<ICrmDbContextResolver, CrmDbContextResolver>();

        // P3-04: audit + structured telemetry (CompositeAiCallAuditSink from AiFramework)
        services.AddScoped<ApiSideAiCallAuditSink>();
        services.AddScoped<IAiCallAuditSink>(sp =>
            new CompositeAiCallAuditSink(
                sp.GetRequiredService<ApiSideAiCallAuditSink>(),
                sp.GetService<IAiTelemetrySink>() ?? new NullAiTelemetrySink()));

        services.AddScoped<LeadFitScoreFeature>();
        services.AddScoped<LeadFitScoreEnrichmentConsumer>();
        services.AddScoped<AiProviderFallbackChain>();
        // ── MediatR ────────────────────────────────────────────────────────────
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssemblyContaining<CreateAccountHandler>());

        services.AddScoped<CampaignResponseRecordedConsumer>();
        services.AddScoped<IAccountIdentifierRepository, SqlServerAccountIdentifierRepository>();
        services.AddScoped<ConsentEmailSuppressionBridge>();
        return services;
    }
}
