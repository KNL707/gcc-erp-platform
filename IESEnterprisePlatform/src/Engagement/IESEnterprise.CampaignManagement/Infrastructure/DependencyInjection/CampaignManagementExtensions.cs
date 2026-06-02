using FluentValidation;
using IESEnterprise.CampaignManagement.Application.Handlers;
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
    /// Registers all Campaign Management services, repositories, DbContext and validators.
    ///
    /// FIX for Known Issue #1 (Master Handoff §11):
    /// Uses ITenantContext.CurrentTenantSlug + ITenantConnectionResolver.Resolve(slug, "marketing")
    /// instead of configuration.GetConnectionString() fallback.
    /// Aligned with SalesManagement DI registration pattern.
    ///
    /// ITenantConnectionResolver.Resolve() takes TWO string args: (tenantSlug, contextName).
    /// </summary>
    public static IServiceCollection AddCampaignManagement(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // DbContext — per-request tenant connection resolution (ADR-001 Silo pattern)
        services.AddDbContext<MarketingDbContext>((sp, options) =>
        {
            var tenantContext = sp.GetRequiredService<ITenantContext>();
            var connResolver = sp.GetRequiredService<ITenantConnectionResolver>();

            // ITenantConnectionResolver.Resolve(tenantSlug, contextName) — two args (rule 5.3)
            var connString = tenantContext.IsResolved
                ? connResolver.Resolve(tenantContext.CurrentTenantSlug, "marketing")
                : configuration.GetConnectionString("Platform")
                  ?? "Server=THUNDER-BIRD\\SQLML;Database=IES_Enterprise_Model;User Id=sa;Password=sa@2026;TrustServerCertificate=True;";

            options.UseSqlServer(connString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "marketing"));
        });

        // Infrastructure services — scoped (same lifetime as DbContext/request)
        services.AddScoped<CampaignOutboxDispatcher>();
        services.AddScoped<CampaignResponseRecordedPublisher>();

        // Repository registrations — implementations ONLY (interfaces in Domain/Ports/Repositories/)
        services.AddScoped<ICampaignSegmentRepository, SqlServerCampaignSegmentRepository>();
        services.AddScoped<ISingleSendCampaignRepository, SqlServerSingleSendCampaignRepository>();
        services.AddScoped<IWorkflowCampaignRepository, SqlServerWorkflowCampaignRepository>();
        services.AddScoped<ICampaignEnrollmentRepository, SqlServerCampaignEnrollmentRepository>();
        services.AddScoped<ICampaignResponseRepository, SqlServerCampaignResponseRepository>();

        // FluentValidation — register all validators from this assembly
        services.AddValidatorsFromAssemblyContaining<CreateCampaignSegmentValidator>();

        // MediatR handlers are registered via assembly scan in the API/AppHost project:
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(CampaignManagementExtensions).Assembly));
        //services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<CreateCampaignSegmentHandler>());

        return services;
    }
}