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

            // Guard: MassTransit consumers run on background threads with no HTTP
            // context — ITenantContext.IsResolved is false in that scope.
            //
            // FIXED (was silent fallback to ConnectionStrings:Platform): a silent
            // fallback here meant EVERY consumer-triggered write, for EVERY tenant,
            // landed in IES_Enterprise_Model regardless of which tenant the message
            // actually belonged to — a real cross-tenant data-integrity risk, not a
            // safe default. This was only "safe" back when every tenant shared one
            // database; it stopped being safe the moment per-tenant Silo databases
            // became real (RLS_Standard_Pool_Plan_Tenancy_v2.md, Session 1).
            //
            // Now fails loudly and immediately instead. Do not re-add a fallback
            // here — the real fix is TenantContextConsumeFilter (Session 1.5),
            // which populates ITenantContext from the message's TenantId BEFORE
            // this DbContext is ever constructed.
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
        services.AddScoped<IAiCallAuditSink, ApiSideAiCallAuditSink>();
        services.AddScoped<LeadFitScoreFeature>();
        services.AddScoped<LeadFitScoreEnrichmentConsumer>();
        services.AddScoped<AiProviderFallbackChain>();
        // ── MediatR ────────────────────────────────────────────────────────────
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssemblyContaining<CreateAccountHandler>());

        // ── Consumer registration ──────────────────────────────────────────────
        // CampaignResponseRecordedConsumer is registered into the platform-level
        // MassTransit bus configured in Api/Program.cs via AddConsumer<T>().
        // Registered here as Scoped so the DI container can resolve its
        // IMediator dependency correctly at consume time.
        services.AddScoped<CampaignResponseRecordedConsumer>();

        return services;
    }
}