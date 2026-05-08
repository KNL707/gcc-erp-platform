using FluentValidation;
using IESEnterprise.CampaignManagement.Application.Validators;
using IESEnterprise.CampaignManagement.Domain.Ports.Repositories;
using IESEnterprise.CampaignManagement.Infrastructure.Messaging;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence;
using IESEnterprise.CampaignManagement.Infrastructure.Persistence.Repositories;
using IESEnterprise.Platform.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IESEnterprise.CampaignManagement.Infrastructure.DependencyInjection;

public static class CampaignManagementExtensions
{
    /// <summary>
    /// Registers all CampaignManagement infrastructure:
    /// MarketingDbContext, repositories, FluentValidation validators,
    /// and the MassTransit Outbox dispatcher for CampaignResponseRecorded.
    /// MediatR handlers are picked up via assembly scan in the host project.
    /// </summary>
    public static IServiceCollection AddCampaignManagement(
        this IServiceCollection services,
        IConfiguration          configuration)
    {
        // ── DbContext ─────────────────────────────────────────────────────────
        // Connection string resolution requires the tenant slug from the current
        // HTTP request context. This follows the same pattern as other bounded
        // contexts in this platform — the host registers a factory delegate that
        // resolves ITenantConnectionResolver at request time.
        // For design-time migrations, MarketingDbContextFactory handles this directly.
        services.AddDbContext<MarketingDbContext>((sp, opts) =>
        {
            var schemaResolver = sp.GetRequiredService<ITenantSchemaResolver>();

            // Connection string is resolved by the host's DbContext factory delegate
            // which has access to the scoped ITenantContext populated by middleware.
            // Retrieve from named connection registered by host during tenant resolution.
            var connString = configuration.GetConnectionString("marketing")
                ?? configuration.GetConnectionString("Platform")
                ?? throw new InvalidOperationException(
                    "No connection string found for CampaignManagement context.");

            opts.UseSqlServer(connString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", schemaResolver.Resolve("marketing")));
        });

        // ── Repositories ──────────────────────────────────────────────────────
        services.AddScoped<ICampaignSegmentRepository,     SqlServerCampaignSegmentRepository>();
        services.AddScoped<ISingleSendCampaignRepository,  SqlServerSingleSendCampaignRepository>();
        services.AddScoped<IWorkflowCampaignRepository,    SqlServerWorkflowCampaignRepository>();
        services.AddScoped<ICampaignEnrollmentRepository,  SqlServerCampaignEnrollmentRepository>();
        services.AddScoped<ICampaignResponseRepository,    SqlServerCampaignResponseRepository>();

        // ── Outbox Dispatcher ─────────────────────────────────────────────────
        // Injected into SqlServerCampaignResponseRepository.
        // IPublishEndpoint is registered by MassTransit in the host project.
        services.AddScoped<CampaignOutboxDispatcher>();

        // ── FluentValidation ──────────────────────────────────────────────────
        services.AddValidatorsFromAssemblyContaining<CreateCampaignSegmentValidator>();

        return services;
    }
}
