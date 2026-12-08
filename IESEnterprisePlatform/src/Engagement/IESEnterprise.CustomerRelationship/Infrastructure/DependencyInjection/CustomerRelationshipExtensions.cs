using IESEnterprise.CustomerRelationship.Application.Commands;
using IESEnterprise.CustomerRelationship.Application.Services;
using IESEnterprise.CustomerRelationship.Application.Services.Ai;
using IESEnterprise.CustomerRelationship.Domain.Ports;
using IESEnterprise.CustomerRelationship.Domain.Ports.Repositories;
using IESEnterprise.CustomerRelationship.Infrastructure.Messaging;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence;
using IESEnterprise.CustomerRelationship.Infrastructure.Persistence.Repositories;
using IESEnterprise.Platform.AiFramework.Services.Ai;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.CustomerRelationship.Infrastructure.DependencyInjection;

public static class CustomerRelationshipExtensions
{
    public static IServiceCollection AddCustomerRelationship(
        this IServiceCollection services,
        string? connectionString = null)
    {
        // Persistence registration is owned by the host (Api) via
        // ICrmDbContextResolver + AddDbContext — see Program.cs.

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
        services.AddScoped<OpportunityHealthNarrationFeature>();
        services.AddScoped<OpportunityHealthEnrichmentConsumer>();
        services.AddScoped<AiProviderFallbackChain>();
        // ── MediatR ────────────────────────────────────────────────────────────
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssemblyContaining<CreateAccountHandler>());

        services.AddScoped<CampaignResponseRecordedConsumer>();

        return services;
    }
}
